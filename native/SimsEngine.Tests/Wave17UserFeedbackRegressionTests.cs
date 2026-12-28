using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using SimsSDL.Client;
using SimsSDL.Core;
using SimsSDL.UI;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

[Collection("UI rendering")]
public sealed class Wave17UserFeedbackRegressionTests
{
    private static string? LocateGameDirectory() => TestGameLocator.Locate();

    private static IReadOnlyList<string> LocatePackDirectories(string gameDir)
    {
        var packsRoot = Path.GetFullPath(Path.Combine(gameDir, "..", "..", "packs"));
        var dirs = new List<string>();
        foreach (var name in new[] { "example", "seasons" })
        {
            var candidate = Path.Combine(packsRoot, name);
            if (Directory.Exists(candidate))
            {
                dirs.Add(candidate);
            }
        }
        return dirs;
    }

    private static (string TempRoot, string Profile, string Session) CreateIsolatedProfile(
        string gameDir, params short[] houses)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-wave17-" + Guid.NewGuid().ToString("N"));
        var profile = Path.Combine(tempRoot, "runtime", "profiles", "test");
        var userData = Path.Combine(profile, "UserData");
        Directory.CreateDirectory(Path.Combine(userData, "Houses"));
        var charsDir = Path.Combine(userData, "Characters");
        Directory.CreateDirectory(charsDir);
        foreach (var charFile in Directory.EnumerateFiles(Path.Combine(gameDir, "UserData", "Characters")))
        {
            File.Copy(charFile, Path.Combine(charsDir, Path.GetFileName(charFile)));
        }

        File.Copy(Path.Combine(gameDir, "UserData", "Neighborhood.iff"), Path.Combine(userData, "Neighborhood.iff"));
        foreach (var extra in new[] { "LotZoning.iff", "LotLocations.iff", "StreetNames.iff" })
        {
            var extraPath = Path.Combine(gameDir, "UserData", extra);
            if (File.Exists(extraPath))
            {
                File.Copy(extraPath, Path.Combine(userData, extra));
            }
        }

        foreach (var house in houses)
        {
            var src = Path.Combine(gameDir, "UserData", "Houses", $"House{house:D2}.iff");
            if (File.Exists(src))
            {
                File.Copy(src, Path.Combine(userData, "Houses", $"House{house:D2}.iff"));
            }
        }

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

    private static void DeleteTempTree(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            return;
        }

        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch
        {
            SessionSweeper.DeleteEntrySafely(path);
        }
    }

    [Fact]
    public async Task PackMounts_IsSymbolicLink_SessionSweeperBomFree_AndSharedContentMountRecovery()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-wave17-packs-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var missingTarget = Path.Combine(tempRoot, "missing", "content");
            Assert.False(PackContentPaths.IsSymbolicLink(missingTarget));

            var realFile = Path.Combine(tempRoot, "target.txt");
            File.WriteAllText(realFile, "ok");
            Assert.False(PackContentPaths.IsSymbolicLink(realFile));
            var linkFile = Path.Combine(tempRoot, "target-link.txt");
            try
            {
                File.CreateSymbolicLink(linkFile, realFile);
                Assert.True(PackContentPaths.IsSymbolicLink(linkFile));
            }
            catch (IOException) when (OperatingSystem.IsWindows())
            {
            }

            var sessionDir = Path.Combine(tempRoot, "session");
            Directory.CreateDirectory(sessionDir);
            SessionSweeper.Claim(sessionDir);
            var ownerBytes = File.ReadAllBytes(Path.Combine(sessionDir, SessionSweeper.OwnerFile));
            Assert.NotEmpty(ownerBytes);
            Assert.InRange(ownerBytes[0], (byte)'0', (byte)'9');

            var gameDir = LocateGameDirectory();
            if (gameDir is null)
            {
                return;
            }

            var packDirs = LocatePackDirectories(gameDir);
            var content = new GameContent(gameDir, packDirs);

            var freshMount = Path.Combine(tempRoot, "fresh", "content");
            content.Materialize(freshMount, cacheIdentity: "wave17-fresh", nativeOverlay: true);
            Assert.True(Directory.Exists(freshMount));

            var staleDataRoot = Path.Combine(tempRoot, "data-root");
            Directory.CreateDirectory(staleDataRoot);
            var identity = string.Join(
                '\n',
                PackContentPaths.ResolveSymlinksInPath(staleDataRoot),
                PackContentPaths.ResolveSymlinksInPath(content.Root),
                content.Packs.Report().Fingerprint,
                "native");
            var key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
            var staleMount = Path.Combine(staleDataRoot, "runtime", "content", key, "content");
            Directory.CreateDirectory(staleMount);

            var resolvedMount = await SimulationBridge.SharedContentMount(content, staleDataRoot, nativeEngine: true);
            Assert.True(Directory.Exists(resolvedMount));
            Assert.True(File.Exists(Path.Combine(resolvedMount, ".pack-stack.json")));
        }
        finally
        {
            DeleteTempTree(tempRoot);
        }
    }

    [Fact]
    public void LiveOverlayMount_InvalidatesCacheWhenNewDownloadSubfolderIsAdded()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sims-live-overlay-cache-{Guid.NewGuid():N}");
        try
        {
            var gameRoot = Path.Combine(tempRoot, "game");
            Directory.CreateDirectory(Path.Combine(gameRoot, "UIGraphics"));
            File.WriteAllBytes(Path.Combine(gameRoot, "UIGraphics", "UIGraphics.far"),
                [.. Encoding.ASCII.GetBytes("FAR!byAZ"), 1, 0, 0, 0, 16, 0, 0, 0, 0, 0, 0, 0]);
            Directory.CreateDirectory(Path.Combine(gameRoot, "Downloads", "ExistingMod"));
            File.WriteAllBytes(Path.Combine(gameRoot, "Downloads", "ExistingMod", "existing.iff"), [1, 2, 3]);

            var packDir = Path.Combine(tempRoot, "pack");
            Directory.CreateDirectory(Path.Combine(packDir, "files", "Downloads", "PackItem"));
            File.WriteAllText(Path.Combine(packDir, "pack.json"), """{"schemaVersion":1,"id":"test.pack","name":"Test Pack","version":"1.0.0","baseGameVersion":"1.90","dependencies":[],"overrides":[]}""");
            File.WriteAllBytes(Path.Combine(packDir, "files", "Downloads", "PackItem", "pack.txt"), [4, 5, 6]);

            var content = new GameContent(gameRoot, [packDir]);
            var mount = Path.Combine(tempRoot, "mount", "content");
            content.Materialize(mount, cacheIdentity: "test-id", nativeOverlay: true);

            Assert.True(content.ReusableMount(mount, "test-id"));
            Assert.True(Directory.Exists(Path.Combine(mount, "Downloads", "ExistingMod")));

            Directory.CreateDirectory(Path.Combine(gameRoot, "Downloads", "7dsgenerallee"));
            File.WriteAllBytes(Path.Combine(gameRoot, "Downloads", "7dsgenerallee", "7dsgenerallee.iff"), [7, 8, 9]);

            Assert.False(content.ReusableMount(mount, "test-id"));
        }
        finally
        {
            DeleteTempTree(tempRoot);
        }
    }

    [InstalledFact]
    public void CutawayAndDownWallModes_EmitLoweredWallCrossSectionCapsExcludingDoorways()
    {
        var gameDir = LocateGameDirectory();
        var house05 = gameDir is null ? null : Path.Combine(gameDir, "UserData", "Houses", "House05.iff");
        if (gameDir is null || !File.Exists(house05))
        {
            return;
        }

        var boot = WorldBootstrap.Load(gameDir, house05!);
        var roomMap = boot.World.LotRoomMaps[1];
        var indoorRoom = Enumerable.Range(0, 64)
            .SelectMany(x => Enumerable.Range(0, 64).Select(y => roomMap.RoomAt(x, y)))
            .First(r => !roomMap.IsOutside(r));

        var tempDir = Path.Combine(Path.GetTempPath(), "sims-wave17-walls-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var downPath = SceneExporter.Export(
                boot.Lot, boot.World, boot.Registry, gameDir, tempDir,
                house: 5, revision: 1, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            using (var downDoc = JsonDocument.Parse(File.ReadAllBytes(downPath)))
            {
                var textures = downDoc.RootElement.GetProperty("textures");
                var junctions = downDoc.RootElement.GetProperty("sprites").EnumerateArray()
                    .Where(s => s.TryGetProperty("junction", out var j) && j.ValueKind == JsonValueKind.Object)
                    .ToArray();
                var downCaps = junctions.Where(s => s.GetProperty("junction").GetProperty("down").GetBoolean()).ToArray();
                Assert.NotEmpty(downCaps);

                var texIdx = downCaps[0].GetProperty("texture").GetInt32();
                var texFile = textures[texIdx].GetProperty("file").GetString()!;
                var fullTexPath = Path.Combine(tempDir, texFile);
                Assert.True(File.Exists(fullTexPath));
                Assert.True(new FileInfo(fullTexPath).Length > 0);
            }

            var cutawayPath = SceneExporter.Export(
                boot.Lot, boot.World, boot.Registry, gameDir, tempDir,
                house: 5, revision: 2, viewLevel: 1, wallMode: "cutaway", cameraOrientation: 0,
                cutawayRooms: [indoorRoom]);
            using (var cutawayDoc = JsonDocument.Parse(File.ReadAllBytes(cutawayPath)))
            {
                var junctions = cutawayDoc.RootElement.GetProperty("sprites").EnumerateArray()
                    .Where(s => s.TryGetProperty("junction", out var j) && j.ValueKind == JsonValueKind.Object)
                    .ToArray();
                Assert.Contains(junctions, s => s.GetProperty("junction").GetProperty("down").GetBoolean());
                Assert.Contains(junctions, s => !s.GetProperty("junction").GetProperty("down").GetBoolean());
            }

            var testWalls = LotWalls.Read(boot.Lot, 1);
            for (var x = 0; x < LotWalls.Size; x++)
            for (var y = 0; y < LotWalls.Size; y++)
            {
                testWalls[x, y].Clear();
            }
            byte[] singleWallRecord = [1, 0x0f, 1, 1, 0, 0, 0, 0];
            singleWallRecord.CopyTo(testWalls[10, 12]);
            singleWallRecord.CopyTo(testWalls[20, 12]);
            var minLot = testWalls.WriteTo(boot.Lot);
            var minMap = RoomMap.Build(minLot, 1, 64, 64);
            var minWorld = new SimulationWorld { Host = null };
            minWorld.Clock.Restore(12, 0, 0);
            minWorld.LotRoomMaps[1] = minMap;
            foreach (var roomId in minMap.RoomIds)
            {
                minWorld.PersonRoomMotiveEntries[roomId] = new PersonRoomMotiveEntry(100f, IsOutside: minMap.IsOutside(roomId));
            }

            var doorEntry = boot.Registry.Entries.FirstOrDefault(e =>
                e.Definition[ObjdField.RoomSort] == 0 &&
                e.Definition[ObjdField.BuildModeType] == 1 &&
                e.Definition[ObjdField.WallStyle] > 0);
            Assert.NotNull(doorEntry);
            var doorObj = new XObject(10, doorEntry!.Definition.Fields.Select(v => (short)v).ToArray())
            {
                TypeRecord = new TypeRecord(unchecked((int)doorEntry.Guid)),
                Position = new ObjectPosition(10 * 16 + 8, 12 * 16 + 8, 1),
            };
            doorObj[ObjectData.FlagField2] = unchecked((short)0x8000);
            doorObj[ObjectData.WallPlacementFlags] = 1;
            doorObj[ObjectData.Direction] = 6;
            minWorld.Add(doorObj);

            var doorOnlyPath = SceneExporter.Export(
                minLot, minWorld, boot.Registry, gameDir, tempDir,
                house: 98, revision: 1, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            using var doorDoc = JsonDocument.Parse(File.ReadAllBytes(doorOnlyPath));
            var minJunctions = doorDoc.RootElement.GetProperty("sprites").EnumerateArray()
                .Where(s => s.TryGetProperty("junction", out var j) &&
                            j.ValueKind == JsonValueKind.Object &&
                            j.GetProperty("down").GetBoolean())
                .ToArray();
            var doorCaps = minJunctions
                .Where(s =>
                {
                    var j = s.GetProperty("junction");
                    return j.GetProperty("x").GetInt32() == 10 && j.GetProperty("y").GetInt32() is 12 or 13;
                })
                .ToArray();
            var wallCaps = minJunctions
                .Where(s =>
                {
                    var j = s.GetProperty("junction");
                    return j.GetProperty("x").GetInt32() == 20 && j.GetProperty("y").GetInt32() is 12 or 13;
                })
                .ToArray();
            Assert.Empty(doorCaps);
            Assert.NotEmpty(wallCaps);
        }
        finally
        {
            DeleteTempTree(tempDir);
        }
    }

    [InstalledFact]
    public void SimulationServer_IncludesOperationInResponses_AndPreviewsDoorsAndWindowsOnCutawayWalls()
    {
        var gameDir = LocateGameDirectory();
        var house05 = gameDir is null ? null : Path.Combine(gameDir, "UserData", "Houses", "House05.iff");
        if (gameDir is null || !File.Exists(house05) || !File.Exists(Path.Combine(gameDir, "UserData", "Neighborhood.iff")))
        {
            return;
        }

        var previousNeighborhood = Neighborhoods.Current;
        var (tempRoot, profile, session) = CreateIsolatedProfile(gameDir, 5);
        try
        {
            Neighborhoods.Current = 1;
            using var outputStream = new MemoryStream();
            using var writer = new StreamWriter(outputStream, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 5, writer);
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"wallsDown","op":"walls","mode":"down"}"""));
            var wallsEvents = DrainEvents(outputStream, writer);
            var wallsResp = ResponseFor(wallsEvents, "wallsDown");
            Assert.True(wallsResp.GetProperty("ok").GetBoolean());
            Assert.Equal("walls", wallsResp.GetProperty("operation").GetString());

            Assert.True(server.Handle("""{"id":"viewEdit","op":"view","editing":true,"doorWindowTool":true}"""));
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"catDoor","op":"catalogPage","category":8,"offset":0,"count":8}"""));
            var doorCat = ResponseFor(DrainEvents(outputStream, writer), "catDoor");
            var doorGuid = doorCat.GetProperty("result").GetProperty("items")[0].GetProperty("guid").GetUInt32();

            Assert.True(server.Handle("""{"id":"catWindow","op":"catalogPage","category":9,"offset":0,"count":8}"""));
            var windowCat = ResponseFor(DrainEvents(outputStream, writer), "catWindow");
            var windowGuid = windowCat.GetProperty("result").GetProperty("items")[0].GetProperty("guid").GetUInt32();

            var walls = LotWalls.Read(new IffFile(File.ReadAllBytes(house05!), "House05.iff"), 1);

            (int TileX, int TileY, int WallDir, int ValidDir, JsonElement Ghost)? FindValidWallPreview(uint guid)
            {
                for (var y = 8; y < 56; y++)
                for (var x = 8; x < 56; x++)
                {
                    var cell = walls[x, y];
                    var candidates = new List<(int WallDir, int Dir)>();
                    if ((cell[0] & 1) != 0 && cell[2] == 1)
                    {
                        candidates.Add((0, 64));
                    }
                    if ((cell[0] & 2) != 0 && cell[3] == 1)
                    {
                        candidates.Add((1, 1));
                    }

                    foreach (var (wallDir, initDir) in candidates)
                    {
                        var cmd = JsonSerializer.Serialize(new
                        {
                            id = "probe",
                            op = "previewObject",
                            guid,
                            x = x * 16 + 8,
                            y = y * 16 + 8,
                            level = 1,
                            direction = initDir,
                            wallDirection = wallDir,
                        });
                        Assert.True(server.Handle(cmd));
                        var resp = ResponseFor(DrainEvents(outputStream, writer), "probe");
                        var result = resp.GetProperty("result");
                        if (result.GetProperty("valid").GetBoolean() &&
                            result.TryGetProperty("ghost", out var g) &&
                            g.ValueKind == JsonValueKind.Object)
                        {
                            return (x, y, wallDir, result.GetProperty("direction").GetInt32(), g);
                        }
                    }
                }
                return null;
            }

            var doorMatch = FindValidWallPreview(doorGuid);
            Assert.NotNull(doorMatch);
            var doorSprites = doorMatch!.Value.Ghost.GetProperty("scene").GetProperty("sprites");
            Assert.True(doorSprites.GetArrayLength() > 0);

            var oppositeDir = doorMatch.Value.ValidDir switch { 1 => 16, 16 => 1, 4 => 64, _ => 4 };
            Assert.True(server.Handle(JsonSerializer.Serialize(new
            {
                id = "doorFlip",
                op = "previewObject",
                guid = doorGuid,
                x = doorMatch.Value.TileX * 16 + 8,
                y = doorMatch.Value.TileY * 16 + 8,
                level = 1,
                direction = oppositeDir,
                wallDirection = doorMatch.Value.WallDir,
            })));
            var doorFlipResp = ResponseFor(DrainEvents(outputStream, writer), "doorFlip");
            Assert.Equal("previewObject", doorFlipResp.GetProperty("operation").GetString());
            var doorFlipRes = doorFlipResp.GetProperty("result");
            Assert.True(doorFlipRes.GetProperty("valid").GetBoolean());
            Assert.Equal(doorMatch.Value.ValidDir, doorFlipRes.GetProperty("direction").GetInt32());

            Assert.True(server.Handle(JsonSerializer.Serialize(new
            {
                id = "wallsCut",
                op = "walls",
                mode = "cutaway",
                x = doorMatch.Value.TileX,
                y = doorMatch.Value.TileY,
                zoom = 2,
                doorWindowTool = true,
            })));
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle(JsonSerializer.Serialize(new
            {
                id = "doorCut",
                op = "previewObject",
                guid = doorGuid,
                x = doorMatch.Value.TileX * 16 + 8,
                y = doorMatch.Value.TileY * 16 + 8,
                level = 1,
                direction = doorMatch.Value.ValidDir,
                wallDirection = doorMatch.Value.WallDir,
            })));
            var doorCutResp = ResponseFor(DrainEvents(outputStream, writer), "doorCut");
            Assert.Equal("previewObject", doorCutResp.GetProperty("operation").GetString());
            var doorCutRes = doorCutResp.GetProperty("result");
            Assert.True(doorCutRes.GetProperty("valid").GetBoolean());
            Assert.True(doorCutRes.GetProperty("ghost").GetProperty("scene").GetProperty("sprites").GetArrayLength() > 0);

            var windowMatch = FindValidWallPreview(windowGuid);
            Assert.NotNull(windowMatch);
            Assert.True(windowMatch!.Value.Ghost.GetProperty("scene").GetProperty("sprites").GetArrayLength() > 0);
        }
        finally
        {
            Neighborhoods.Current = previousNeighborhood;
            DeleteTempTree(tempRoot);
        }
    }

    [Fact]
    public void PushInteraction_OnMultiTileChildWithoutOwnTtab_PreservesChildAsOwnerForBoardingGuards()
    {
        var host = new PrimitiveTestHost();
        var world = new SimulationWorld { Host = host };
        var person = world.Add(new XPerson(11, PrimitiveTestWorld.Definition(XPerson.PersonType)));

        var guardBody = new ChunkBuilder()
            .U16(0x8002).S16(1).U8(0).U8(0).U8(0).U8(0).U32(0)
            .U16(2).U8(BhavInstruction.ReturnTrue).U8(BhavInstruction.ReturnFalse)
            .Raw(PrimitiveTestWorld.Expression(
                lhs: 3,
                rhs: person.Id,
                op: (byte)ExpressionOperator.EqualTo,
                lhsOwner: (byte)DataOwner.StackObjectAttribute,
                rhsOwner: (byte)DataOwner.Literal))
            .ToArray();
        var ttabBody = new ChunkBuilder().S16(1).S16(8)
            .U16(4100).U16(4101).S32(0).U32(0).S32(1).U32(0).F32(0).U32(0).S32(0)
            .ToArray();
        var file = new IffFile(ChunkBuilder.File(("BHAV", 4101, guardBody), ("TTAB", 1, ttabBody)), "vehicle.iff");
        var scope = new BehaviorScope(file, file, null);
        var table = InteractionTable.Read(file, file.Find(ResourceType.Parse("TTAB"), 1)!);

        var leadDef = PrimitiveTestWorld.Definition();
        leadDef[(int)ObjdField.MasterId] = 1;
        leadDef[(int)ObjdField.SubIndex] = -1;
        leadDef[(int)ObjdField.InteractionGroup] = -1;
        leadDef[(int)ObjdField.NumAttributes] = 8;
        var lead = world.Add(new XObject(20, leadDef, attributes: 8)
        {
            TypeRecord = new TypeRecord(20) { Interactions = table, BehaviorScope = scope },
        });

        var childDef = PrimitiveTestWorld.Definition();
        childDef[(int)ObjdField.MasterId] = 1;
        childDef[(int)ObjdField.SubIndex] = 4;
        childDef[(int)ObjdField.InteractionGroup] = 1;
        childDef[(int)ObjdField.NumAttributes] = 8;
        var child = world.Add(new XObject(21, childDef, attributes: 8)
        {
            MultiTileMasterId = lead.Id,
            TypeRecord = new TypeRecord(21) { Interactions = null, BehaviorScope = scope },
        });
        lead.MultiTileNextId = child.Id;

        lead.Attributes[3] = 0;
        child.Attributes[3] = person.Id;

        var caller = world.Add(new XObject(30, PrimitiveTestWorld.Definition()));
        caller.SetObjectTableEntry(1, child);
        caller.SetObjectTableEntry(person.Id, person);
        var frame = new StackFrame(person.Id, [1], [0, 0]);
        var context = new TreeContext(world, caller, frame);

        Assert.Same(table, world.EffectiveInteractions(child));
        Assert.Equal(PrimitiveResult.True, PushInteractionPrimitive.Execute(context, [1, 0, 3, 0, 0, 0, 0, 0]));
        Assert.Equal(1, person.ActionQueueEnd);

        var queued = person.ActionQueue[0];
        Assert.Same(child, queued.Owner);
        Assert.Same(child, queued.Secondary);

        InteractionTestEvaluator.Evaluate(world, person, [queued], autonomy: false);
        Assert.NotEqual(0, queued.Flags & InteractionTestEvaluator.Passed);
    }

    [Fact]
    public void FullscreenOverlayScale_AspectFitsLargeViewportsAndKeepsSmallScaling()
    {
        Assert.Equal(2.3, OriginalUIScalingLayout.FullscreenOverlayScale(new CGSize(2560, 1600), 2.0f), 4);
        Assert.Equal(1.15, OriginalUIScalingLayout.FullscreenOverlayScale(new CGSize(1920, 1080), 1.0f), 4);
        Assert.Equal(0.5, OriginalUIScalingLayout.FullscreenOverlayScale(new CGSize(400, 300), 1.0f), 4);
    }

    [InstalledFact]
    public void SimsBitmapFont_RasterizeHiDpi_Produces4xCrispPixelsWhilePreservingLogicalMetrics()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir();

        var content = new GameContent(gameDir, LocatePackDirectories(gameDir));
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        Assert.Equal(4, SimsBitmapFont.HiDpiScale);

        var raster = font.RasterizeHiDpi("5 Sim Lane", (255, 255, 255), logicalMargin: 0);
        Assert.Equal(Math.Max(1, font.TextWidth("5 Sim Lane")), raster.LogicalWidth);
        Assert.Equal(Math.Max(1, font.LineHeight), raster.LogicalHeight);
        Assert.Equal(raster.LogicalWidth * 4, raster.PixelWidth);
        Assert.Equal(raster.LogicalHeight * 4, raster.PixelHeight);
        Assert.Equal(raster.PixelWidth * raster.PixelHeight * 4, raster.Rgba.Length);

        var hasOpaqueGlyph = false;
        var hasAntiAliasedEdge = false;
        for (var i = 3; i < raster.Rgba.Length; i += 4)
        {
            var alpha = raster.Rgba[i];
            if (alpha == 255)
            {
                hasOpaqueGlyph = true;
            }
            else if (alpha is > 0 and < 255)
            {
                hasAntiAliasedEdge = true;
            }
        }
        Assert.True(hasOpaqueGlyph);
        Assert.True(hasAntiAliasedEdge);

        var tip = PlacementTooltip.RasterizeHiDpi("Switch to Downtown View", font);
        Assert.Equal(tip.LogicalWidth * 4, tip.PixelWidth);
        Assert.Equal(tip.LogicalHeight * 4, tip.PixelHeight);
        Assert.Equal((byte)0, tip.Rgba[0]);
        Assert.Equal((byte)0, tip.Rgba[1]);
        Assert.Equal((byte)0, tip.Rgba[2]);
        Assert.Equal((byte)255, tip.Rgba[3]);

        var interiorOffset = (4 * tip.PixelWidth + 4) * 4;
        Assert.Equal((byte)255, tip.Rgba[interiorOffset]);
        Assert.Equal((byte)255, tip.Rgba[interiorOffset + 1]);
        Assert.Equal((byte)224, tip.Rgba[interiorOffset + 2]);
        Assert.Equal((byte)255, tip.Rgba[interiorOffset + 3]);

        for (var i = 3; i < tip.Rgba.Length; i += 4)
        {
            Assert.Equal((byte)255, tip.Rgba[i]);
        }
    }

    [InstalledFact]
    public void NeighborhoodOverlay_RolloverAndBannerTooltip_AreOpaqueAndHiDpi()
    {
        var gameDir = LocateGameDirectory();
        if (gameDir is null
            || !File.Exists(Path.Combine(gameDir, "UserData", "Neighborhood.iff"))
            || !File.Exists(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")))
        {
            return;
        }

        var previousNeighborhood = Neighborhoods.Current;
        var (tempRoot, profile, session) = CreateIsolatedProfile(gameDir, 5);
        try
        {
            Neighborhoods.Current = 1;
            using var outputStream = new MemoryStream();
            using var writer = new StreamWriter(outputStream, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 0, writer);
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"ngh","op":"neighborhood","mode":1}"""));
            var nghResp = ResponseFor(DrainEvents(outputStream, writer), "ngh");
            Assert.True(nghResp.GetProperty("ok").GetBoolean());

            var manifestPath = Path.Combine(session, "neighborhood.json");
            Assert.True(File.Exists(manifestPath));

            var content = new GameContent(gameDir, LocatePackDirectories(gameDir));
            var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
            var overlay = new OriginalNeighborhoodOverlay(content, new UIDevice(), manifestPath, session, font);

            var canvas = new CGSize(1600, 1000);
            const float uiScale = 2f;
            var baseCount = overlay.DrawItems(canvas, uiScale, time: 0.0).Count;

            var house5 = overlay.Controls(canvas, uiScale).Single(c => c.Label.EndsWith(" 5", StringComparison.Ordinal));
            overlay.UpdateHover(new CGPoint(house5.Rect.MidX, house5.Rect.MidY), canvas, uiScale);
            Assert.Equal(5, overlay.HoveredHouse);

            var hoverItems = overlay.DrawItems(canvas, uiScale, time: 0.0);
            Assert.True(hoverItems.Count >= baseCount + 16);

            var backgroundSlices = hoverItems.Where(i => i.Image.Size == new CGSize(111, 111)).ToArray();
            Assert.Equal(9, backgroundSlices.Length);
            var expectedSliceOpacity = backgroundSlices[0].Opacity;
            Assert.InRange(expectedSliceOpacity, 0.75f, 0.92f);
            foreach (var slice in backgroundSlices)
            {
                Assert.Equal(expectedSliceOpacity, slice.Opacity);
                Assert.Equal(Math.Round(slice.Rect.MinX), slice.Rect.MinX);
                Assert.Equal(Math.Round(slice.Rect.MaxX), slice.Rect.MaxX);
                Assert.Equal(Math.Round(slice.Rect.MinY), slice.Rect.MinY);
                Assert.Equal(Math.Round(slice.Rect.MaxY), slice.Rect.MaxY);
            }
            Assert.Equal(backgroundSlices[0].Rect.MaxX, backgroundSlices[1].Rect.MinX);
            Assert.Equal(backgroundSlices[1].Rect.MaxX, backgroundSlices[2].Rect.MinX);
            Assert.Equal(backgroundSlices[0].Rect.MaxY, backgroundSlices[3].Rect.MinY);
            Assert.Equal(backgroundSlices[3].Rect.MaxY, backgroundSlices[6].Rect.MinY);

            foreach (var item in hoverItems.Where(i => i.Image.Size != new CGSize(111, 111)))
            {
                Assert.Equal(1f, item.Opacity);
            }
            var bgTex = backgroundSlices[0].Image.Texture;
            var bgCenterOffset = (55 * bgTex.Width + 55) * 4;
            Assert.Equal((byte)255, bgTex.Pixels[bgCenterOffset + 3]);

            var hiDpiLines = hoverItems
                .Where(i => i.Image.Texture.Height == (int)i.Image.Size.Height * 4 && i.Image.Size.Height == font.LineHeight)
                .ToArray();
            Assert.True(hiDpiLines.Length >= 4);

            for (var p = hoverItems.Count - 3; p < hoverItems.Count; p++)
            {
                var portrait = hoverItems[p];
                Assert.Equal(new CGSize(25, 25), portrait.Image.Size);
                Assert.Equal(1f, portrait.Opacity);
                var tex = portrait.Image.Texture;
                var centerOffset = (12 * tex.Width + 12) * 4;
                Assert.Equal((byte)255, tex.Pixels[centerOffset + 3]);
            }

            overlay.UpdateHover(new CGPoint(-100, -100), canvas, uiScale);
            var bannerControls = overlay.BannerControls(canvas, uiScale);
            Assert.NotEmpty(bannerControls);
            var bannerTarget = bannerControls.FirstOrDefault(c => c.Label.Contains("Downtown", StringComparison.OrdinalIgnoreCase));
            if (bannerTarget.Label is null)
            {
                bannerTarget = bannerControls[0];
            }

            overlay.UpdateBannerHover(new CGPoint(bannerTarget.Rect.MidX, bannerTarget.Rect.MidY), canvas, quickTips: true, uiScale);
            overlay.DrawItems(canvas, uiScale, time: 1.0);
            Thread.Sleep(280);
            var tipItems = overlay.DrawItems(canvas, uiScale, time: 1.3);

            var tipItem = tipItems[^1];
            Assert.Equal(1f, tipItem.Opacity);
            Assert.Equal(new Vector4(0f, 0f, 1f, 1f), tipItem.UV);
            Assert.Equal((int)tipItem.Image.Size.Width * 4, tipItem.Image.Texture.Width);
            Assert.Equal((int)tipItem.Image.Size.Height * 4, tipItem.Image.Texture.Height);

            var tipPixels = tipItem.Image.Texture.Pixels;
            var tipCornerOffset = (4 * tipItem.Image.Texture.Width + 4) * 4;
            Assert.Equal((byte)255, tipPixels[tipCornerOffset]);
            Assert.Equal((byte)255, tipPixels[tipCornerOffset + 1]);
            Assert.Equal((byte)224, tipPixels[tipCornerOffset + 2]);
            Assert.Equal((byte)255, tipPixels[tipCornerOffset + 3]);
            for (var i = 3; i < tipPixels.Length; i += 4)
            {
                Assert.Equal((byte)255, tipPixels[i]);
            }

            overlay.UpdateBannerHover(new CGPoint(-100, -100), canvas, quickTips: true, uiScale);
            var ui = new SimsSDL.LiveUI(content) { Neighborhood = overlay };
            Assert.False(ui.ShowsLot);
            bool priorSharp = SimsBitmapFont.SharpTextEnabled;
            try
            {
                foreach (bool sharp in new[] { true, false })
                {
                    ui.ApplySharpText(sharp);
                    var nbhdDlg = new OriginalDialogOverlay(
                        GameDialog.LocalProgress("t", "The Sims Unleashed", "Congratulations!"),
                        ui.Font,
                        ui.Device,
                        content);
                    Assert.Same(nbhdDlg.LotFrame.Texture, nbhdDlg.NeighborhoodFrame.Texture);
                    int baseDraws = ui.Draws(new Vector2(1600, 1000), uiScale, speed: 1).Count;
                    ui.GameDialog = nbhdDlg;
                    var withDlg = ui.Draws(new Vector2(1600, 1000), uiScale, speed: 1);
                    Assert.True(withDlg.Count > baseDraws);
                    var frameTex = withDlg[baseDraws].Texture;
                    Assert.Equal((byte)255, frameTex.Pixels[3]);
                    Assert.Equal((byte)255, frameTex.Pixels[((frameTex.Height - 1) * frameTex.Width + (frameTex.Width - 1)) * 4 + 3]);
                    ui.GameDialog = null;
                }
            }
            finally
            {
                ui.ApplySharpText(priorSharp);
            }
        }
        finally
        {
            Neighborhoods.Current = previousNeighborhood;
            DeleteTempTree(tempRoot);
        }
    }

    [Fact]
    public void SharpTextOption_DefaultsTrue_FitsOnGraphicsPage_AndTogglesClassic1xFfn()
    {
        var defaults = new OriginalOptionsPanelOverlay.PlayOptionsState();
        Assert.True(defaults.SharpText);
        Assert.True(SimsBitmapFont.SharpTextEnabled);

        var legacyDeserialized = JsonSerializer.Deserialize<OriginalOptionsPanelOverlay.PlayOptionsState>("{}");
        Assert.True(legacyDeserialized.SharpText);

        Assert.Equal(
            OriginalOptionsPanelOverlay.Page.Graphics,
            OriginalOptionsPanelOverlay.PlayOption.SharpText.Page());
        Assert.True(OriginalOptionsPanelOverlay.PlayOption.SharpText.Value(defaults));
        var toggled = OriginalOptionsPanelOverlay.PlayOption.SharpText.Toggled(defaults);
        Assert.False(toggled.SharpText);

        var gameDir = LocateGameDirectory();
        if (gameDir is null)
        {
            return;
        }

        var content = new GameContent(gameDir, LocatePackDirectories(gameDir));
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        var strings = new OriginalUIStrings(content);
        var panel = new OriginalOptionsPanelOverlay(content, new UIDevice(), strings, font);
        panel.SelectSubpage(OriginalOptionsPanelOverlay.Page.Graphics, 1);

        var canvas = new CGSize(800, 600);
        var controls = panel.Controls(canvas);
        var sharpControl = Assert.Single(controls, c => string.Equals(c.Label, "Sharp Text, on", StringComparison.Ordinal));

        Assert.True(sharpControl.Rect.MinX >= 220);
        Assert.True(sharpControl.Rect.MaxX <= 800);
        Assert.True(sharpControl.Rect.MinY >= 500);
        Assert.True(sharpControl.Rect.MaxY <= 600);

        static bool Intersects(CGRect a, CGRect b) =>
            a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY;

        foreach (var other in controls)
        {
            if (string.Equals(other.Label, sharpControl.Label, StringComparison.Ordinal))
            {
                continue;
            }
            Assert.False(
                Intersects(sharpControl.Rect, other.Rect),
                $"Sharp Text ({sharpControl.Rect}) overlapped {other.Label} ({other.Rect})");
        }

        var hitPoint = new CGPoint(sharpControl.Rect.MidX, sharpControl.Rect.MidY);
        Assert.Equal(OriginalOptionsPanelOverlay.PlayOption.SharpText, panel.OptionAt(hitPoint, canvas));
        panel.Hover(hitPoint, canvas);
        Assert.Equal(OriginalOptionsPanelOverlay.PlayOption.SharpText, panel.HoveredOption);
        Assert.False(string.IsNullOrWhiteSpace(panel.AboutText(hitPoint, canvas)));
        var hoveredParts = panel.Parts(canvas);
        Assert.NotEmpty(hoveredParts);

        var previousSharpText = SimsBitmapFont.SharpTextEnabled;
        try
        {
            SimsBitmapFont.SharpTextEnabled = false;
            var expected1x = font.Rasterize("Bella Goth", (255, 255, 255));
            var fallback = font.RasterizeHiDpi("Bella Goth", (255, 255, 255));
            Assert.Equal(expected1x.Width, fallback.PixelWidth);
            Assert.Equal(expected1x.Height, fallback.PixelHeight);
            Assert.Equal(fallback.LogicalWidth, fallback.PixelWidth);
            Assert.Equal(fallback.LogicalHeight, fallback.PixelHeight);
            Assert.Equal(expected1x.Rgba, fallback.Rgba);

            var classicTip = PlacementTooltip.RasterizeHiDpi("Move in Family", font);
            Assert.Equal(classicTip.LogicalWidth, classicTip.PixelWidth);
            Assert.Equal(classicTip.LogicalHeight, classicTip.PixelHeight);

            panel.PlayOptions = toggled;
            panel.RefreshText();
            var offControl = Assert.Single(panel.Controls(canvas), c => string.Equals(c.Label, "Sharp Text, off", StringComparison.Ordinal));
            Assert.Equal(sharpControl.Rect.MinX, offControl.Rect.MinX);
            Assert.Equal(sharpControl.Rect.MinY, offControl.Rect.MinY);
        }
        finally
        {
            SimsBitmapFont.SharpTextEnabled = previousSharpText;
            panel.PlayOptions = defaults;
            panel.RefreshText();
        }
    }

    [Fact]
    public void Bhav0x8003BigEndianAndMalformedCustomContent_LoadCleanlyWithoutCrashing()
    {
        var bhavData = new byte[13 + 2 * 12];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bhavData, 0x8003);
        bhavData[2] = 0;
        bhavData[3] = 1;
        bhavData[4] = 2;
        bhavData[5] = 1;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bhavData.AsSpan(9, 4), 2u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bhavData.AsSpan(13, 2), 2);
        bhavData[15] = 1;
        bhavData[16] = 0xFF;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bhavData.AsSpan(25, 2), 2);
        bhavData[27] = 0xFE;
        bhavData[28] = 0xFE;

        var badBhavData = new byte[] { 0xFF, 0xFF, 1, 2, 3 };
        var iffBytes = BuildSingleOrMultiChunkIff(
            ("BHAV", 4104, bhavData),
            ("BHAV", 4105, badBhavData));
        var iff = new SimsEngine.Formats.IffFile(iffBytes, "tso_conveyorcontrol.iff");

        var parsed = SimsEngine.Formats.Bhav.Read(iff, iff.Find(SimsEngine.Formats.ResourceType.Bhav, 4104)!);
        Assert.Equal(0x8003, parsed.Signature);
        Assert.Equal(2, parsed.Instructions.Count);
        Assert.Equal(2, parsed.Instructions[0].Opcode);

        var scope = new SimsEngine.Content.BehaviorScope(iff, iff, null);
        Assert.NotNull(scope.Find(4104));
        Assert.Null(scope.Find(4105));
        Assert.NotEqual(0u, SimsEngine.Simulation.SavedLotObjectLoader.SavedTreeFingerprint(scope, 4104));
        Assert.Equal(0u, SimsEngine.Simulation.SavedLotObjectLoader.SavedTreeFingerprint(scope, 4105));
    }

    [Fact]
    public void VectorBannerRenderer_RasterizesAll15EmbeddedSvgsAndDynamicBannerWithZeroPngs()
    {
        string[] stems =
        [
            "thesimslogo", "movein", "import", "bulldoze", "rezone",
            "downtown", "vacation", "studiotown", "magicland", "exit",
            "return", "previous", "next", "inetbtn", "mods",
        ];

        foreach (string stem in stems)
        {
            Assert.True(SimsSDL.UI.VectorBannerRenderer.HasEmbeddedSvg(stem), $"Missing embedded SVG: {stem}");
        }

        var logo = SimsSDL.UI.VectorBannerRenderer.RenderSimsLogo(scale: 4);
        Assert.Equal(280, logo.PixelWidth);
        Assert.Equal(208, logo.PixelHeight);
        Assert.Equal(70, logo.LogicalSize.Width);
        Assert.Equal(52, logo.LogicalSize.Height);
        Assert.Contains(logo.Rgba.Where((_, idx) => idx % 4 == 3), static a => a > 240);

        var modsBtn = SimsSDL.UI.VectorBannerRenderer.RenderButtonStrip(
            "mods",
            SimsSDL.UI.BannerAction.Mods.VectorButtonKind(),
            SimsSDL.UI.BannerAction.Mods.RingCenterX1x(),
            scale: 4);
        Assert.Equal(53 * 4 * 4, modsBtn.PixelWidth);
        Assert.Equal(52 * 4, modsBtn.PixelHeight);
        Assert.Equal(53 * 4, modsBtn.LogicalSize.Width);
        Assert.Equal(52, modsBtn.LogicalSize.Height);

        var rezoneBtn = SimsSDL.UI.VectorBannerRenderer.RenderButtonStrip(
            "rezone",
            SimsSDL.UI.VectorBannerRenderer.ButtonKind.Medallion53,
            25.0f,
            scale: 4);
        Assert.Equal(53 * 4 * 4, rezoneBtn.PixelWidth);
        Assert.Equal(52 * 4, rezoneBtn.PixelHeight);

        var banner = SimsSDL.UI.VectorBannerRenderer.RenderBannerBar([175f, 225f, 275f, 325f, 375f, 425f, 475f, 525f, 575f, 625f, 675f], scale: 4);
        Assert.Equal(3200, banner.PixelWidth);
        Assert.Equal(208, banner.PixelHeight);
        Assert.Equal(800, banner.LogicalSize.Width);
        Assert.Equal(52, banner.LogicalSize.Height);

        Assert.Contains(SimsSDL.UI.BannerAction.Mods, SimsSDL.UI.BannerActionExtensions.ActionsForMapMode(1));
        Assert.Contains(SimsSDL.UI.BannerAction.Mods, SimsSDL.UI.BannerActionExtensions.ActionsForMapMode(2));
        Assert.True(SimsSDL.UI.BannerAction.Mods.HasLowerCollarBulge());
        Assert.Equal(650, SimsSDL.UI.BannerAction.Mods.Position(1).X);
        Assert.Equal(472, SimsSDL.UI.BannerAction.Mods.Position(2).X);
        Assert.Equal(758, SimsSDL.UI.BannerAction.Internet.Position(1).X);
        Assert.Equal(0, SimsSDL.UI.BannerAction.Internet.Position(1).Y);
    }

    [InstalledFact]
    public void ModManager_SupportsPriorityOverrides_AndPersistsSettings()
    {
        var gameDir = LocateGameDirectory();
        if (gameDir is null || !File.Exists(Path.Combine(gameDir, "UIGraphics", "UIGraphics.far")))
        {
            return;
        }

        string tempRoot = Path.Combine(Path.GetTempPath(), "sims-modmgr-" + Guid.NewGuid().ToString("N"));
        string dataRoot = Path.Combine(tempRoot, "Data");
        string packsDir = Path.Combine(dataRoot, "Packs");
        Directory.CreateDirectory(packsDir);

        try
        {
            string packADir = Path.Combine(packsDir, "pack_a");
            string packBDir = Path.Combine(packsDir, "pack_b");
            Directory.CreateDirectory(Path.Combine(packADir, "files", "UIGraphics", "NghUI"));
            Directory.CreateDirectory(Path.Combine(packBDir, "files", "UIGraphics", "NghUI"));

            File.WriteAllText(Path.Combine(packADir, "pack.json"), """
                {
                  "schemaVersion": 1,
                  "baseGameVersion": "1.90",
                  "id": "test.pack.a",
                  "name": "Alpha UI Overhaul",
                  "version": "1.0.0",
                  "dependencies": [],
                  "overrides": []
                }
                """);
            File.WriteAllBytes(Path.Combine(packADir, "files", "UIGraphics", "NghUI", "custom_shared.bmp"), [1, 2, 3]);

            File.WriteAllText(Path.Combine(packBDir, "pack.json"), """
                {
                  "schemaVersion": 1,
                  "baseGameVersion": "1.90",
                  "id": "test.pack.b",
                  "name": "Beta UI Patch",
                  "version": "1.0.0",
                  "dependencies": [],
                  "overrides": []
                }
                """);
            File.WriteAllBytes(Path.Combine(packBDir, "files", "UIGraphics", "NghUI", "custom_shared.bmp"), [9, 9, 9]);

            string userDlDir = Path.Combine(dataRoot, "Downloads", "CustomRetroSofa");
            Directory.CreateDirectory(userDlDir);
            File.WriteAllBytes(Path.Combine(userDlDir, "retro_sofa.iff"), BuildSingleOrMultiChunkIff(("STR#", 1, [0, 0])));

            string repoWorkspace = Path.GetFullPath(Path.Combine(gameDir, ".."));
            if (!Directory.Exists(Path.Combine(repoWorkspace, "packs")))
                repoWorkspace = Path.GetFullPath(Path.Combine(gameDir, "..", ".."));

            var discovered = SimsSDL.ModManager.DiscoverAll(gameDir, workspace: repoWorkspace, dataRoot: dataRoot, cliPacks: null);
            Assert.DoesNotContain(discovered, static m => m.DisplayName == "My first expansion");
            Assert.Contains(discovered, static m => m.DisplayName == "Alpha UI Overhaul");
            Assert.Contains(discovered, static m => m.DisplayName == "Beta UI Patch");
            // Shipped Downloads/<Item>/<Item>.far bonus sets carry Maxis .ndx + .stx manifests; filter by name to tolerate pre-existing CC in live Downloads/.
            var dlDiscovered = Assert.Single(discovered,
                static m => m.Kind == SimsSDL.ModManager.ModEntryKind.DownloadsSubfolder && m.DisplayName == "CustomRetroSofa");
            Assert.Equal("CustomRetroSofa", dlDiscovered.DisplayName);
            Assert.DoesNotContain(discovered, static m => m.DisplayName is "BalloonArch" or "BirthdayCake");

            var (ordered, enabled) = SimsSDL.ModManager.BuildInitialState(discovered, new SimsSDL.ModManager.ModSettingsFile());
            var report = SimsSDL.ModManager.Evaluate(gameDir, dataRoot, ordered, enabled);
            Assert.True(report.CanApply);

            var betaStatus = Assert.Single(report.Entries, static e => e.Mod.DisplayName == "Beta UI Patch");
            Assert.Contains(betaStatus.SoftOverlapNotes, static n => n.Contains("Overrides 1 file from Alpha UI Overhaul", StringComparison.Ordinal));

            ordered.Reverse();
            var reversedSettings = SimsSDL.ModManager.BuildSettingsFromState(ordered, enabled);
            SimsSDL.ModManager.SaveSettings(dataRoot, reversedSettings);

            var mountedContent = SimsSDL.ModManager.LoadConfiguredContent(gameDir, workspace: "", dataRoot: dataRoot, cliPacks: null);
            Assert.Equal(new byte[] { 1, 2, 3 }, mountedContent.Read("UIGraphics/NghUI/custom_shared.bmp"));
        }
        finally
        {
            DeleteTempTree(tempRoot);
        }
    }

    [InstalledFact]
    public void UpscaledNeighborhood4K_FitsFourByThreeWithClassicBlueSurroundAndAnimatedWater()
    {
        var gameDir = LocateGameDirectory();
        if (gameDir is null
            || !Directory.Exists(Path.Combine(gameDir, "ExpansionPack5"))
            || !File.Exists(Path.Combine(gameDir, "UserData", "Neighborhood.iff"))
            || !File.Exists(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")))
        {
            return;
        }

        var previousNeighborhood = Neighborhoods.Current;
        var (tempRoot, profile, session) = CreateIsolatedProfile(gameDir, 5);
        try
        {
            Neighborhoods.Current = 1;
            using var outputStream = new MemoryStream();
            using var writer = new StreamWriter(outputStream, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 0, writer);
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"ngh","op":"neighborhood","mode":1}"""));
            var nghResp = ResponseFor(DrainEvents(outputStream, writer), "ngh");
            Assert.True(nghResp.GetProperty("ok").GetBoolean());

            var manifestPath = Path.Combine(session, "neighborhood.json");
            var content = new GameContent(gameDir, LocatePackDirectories(gameDir));
            var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
            var device = new UIDevice();

            CGSize[] viewports =
            [
                new(3840, 2160),
                new(3024, 1964),
                new(3440, 1440),
                new(5120, 1440),
                new(1200, 1200),
            ];

            int[] mapModes = [1, 2, 3, 5, 7];
            foreach (int mode in mapModes)
            {
                Assert.True(server.Handle($$"""{"id":"ngh-{{mode}}","op":"neighborhood","mode":{{mode}}}"""));
                var modeResp = ResponseFor(DrainEvents(outputStream, writer), $"ngh-{mode}");
                Assert.True(modeResp.GetProperty("ok").GetBoolean(), $"Failed switching to map mode {mode}");

                var overlay = new OriginalNeighborhoodOverlay(content, device, manifestPath, session, font);
                foreach (var vp in viewports)
                {
                    var items = overlay.DrawItems(vp, uiScale: 2f, time: 0.0);
                    Assert.NotEmpty(items);

                    int backdropIdx = -1;
                    for (int k = 0; k < items.Count; k++)
                    {
                        if (items[k].Image.Texture.Width == 3200 && items[k].Image.Texture.Height == 2400)
                        {
                            backdropIdx = k;
                            break;
                        }
                    }
                    Assert.True(backdropIdx > 0, $"Expected blue surround items before 3200x2400 backdrop in mode {mode} on {vp.Width}x{vp.Height}");
                    Assert.Contains(items.Take(backdropIdx), static i => i.Image.Texture.Width == 64 && i.Image.Texture.Height >= 64);

                    var backdrop = items[backdropIdx];
                    double fit = Math.Min(vp.Width / 800.0, vp.Height / 600.0);
                    double expectedLeft = (vp.Width - 800.0 * fit) / 2.0;
                    double expectedTop = (vp.Height - 600.0 * fit) / 2.0;
                    Assert.Equal(expectedLeft, backdrop.Rect.MinX, precision: 2);
                    Assert.Equal(expectedTop, backdrop.Rect.MinY, precision: 2);
                    Assert.Equal(800.0 * fit, backdrop.Rect.Width, precision: 2);
                    Assert.Equal(600.0 * fit, backdrop.Rect.Height, precision: 2);
                    Assert.DoesNotContain(items, static i => i.Image.Texture.Width == 800 && i.Image.Texture.Height == 600);

                    if (mode == 1)
                    {
                        var house5 = overlay.Controls(vp, uiScale: 2f).Single(static c => c.Label.EndsWith(" 5", StringComparison.Ordinal));
                        Assert.Equal(5, overlay.HouseAt(new CGPoint(house5.Rect.MidX, house5.Rect.MidY), vp, uiScale: 2f));
                    }
                    else if (mode == 2)
                    {
                        var controls = overlay.Controls(vp, uiScale: 2f);
                        Assert.NotEmpty(controls);

                        var house26 = controls.Single(static c => c.Label.EndsWith(" 26", StringComparison.Ordinal));
                        var house27 = controls.Single(static c => c.Label.EndsWith(" 27", StringComparison.Ordinal));
                        int idx26 = -1, idx27 = -1;
                        for (int k = backdropIdx + 1; k < items.Count; k++)
                        {
                            if (Math.Abs(items[k].Rect.MidX - house26.Rect.MidX) < 48 && Math.Abs(items[k].Rect.MaxY - house26.Rect.MaxY) < 48)
                                idx26 = k;
                            if (Math.Abs(items[k].Rect.MidX - house27.Rect.MidX) < 48 && Math.Abs(items[k].Rect.MaxY - house27.Rect.MaxY) < 48)
                                idx27 = k;
                        }
                        Assert.True(idx27 >= 0 && idx26 > idx27, $"Expected House 26 (idx={idx26}) drawn after House 27 (idx={idx27})");
                    }
                    else
                    {
                        Assert.NotEmpty(overlay.Controls(vp, uiScale: 2f));
                    }
                }

                var itemsT0 = overlay.DrawItems(viewports[0], uiScale: 2f, time: 0.0);
                var itemsT1 = overlay.DrawItems(viewports[0], uiScale: 2f, time: 0.55);
                int bgIdx0 = itemsT0.ToList().FindIndex(static i => i.Image.Texture.Width == 3200 && i.Image.Texture.Height == 2400);
                int bgIdx1 = itemsT1.ToList().FindIndex(static i => i.Image.Texture.Width == 3200 && i.Image.Texture.Height == 2400);
                Assert.True(bgIdx0 > 0 && bgIdx1 == bgIdx0);
                if (mode is 1 or 2 or 3 or 7)
                {
                    Assert.Equal(itemsT0[bgIdx0].Rect, itemsT0[bgIdx0 + 1].Rect);
                    Assert.Equal(itemsT1[bgIdx1].Rect, itemsT1[bgIdx1 + 1].Rect);
                    Assert.Equal(1600, itemsT1[bgIdx1 + 1].Image.Texture.Width);
                    Assert.Equal(1200, itemsT1[bgIdx1 + 1].Image.Texture.Height);
                    Assert.NotSame(itemsT0[bgIdx0 + 1].Image.Texture, itemsT1[bgIdx1 + 1].Image.Texture);
                }
                else if (mode == 5)
                {
                    Assert.DoesNotContain(itemsT1, static i => i.Image.Texture.Width == 1600 && i.Image.Texture.Height == 1200);
                }
            }
        }
        finally
        {
            Neighborhoods.Current = previousNeighborhood;
            DeleteTempTree(tempRoot);
        }
    }

    private static byte[] BuildSingleOrMultiChunkIff(params (string Type, ushort Id, byte[] Data)[] chunks)
    {
        using var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("IFF FILE 2.5:TYPE FOLLOWED BY SIZE\0 JAMIE DOORNBOS & MAXIS 1"));
        Span<byte> u32 = stackalloc byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(u32, 0u);
        ms.Write(u32);
        foreach (var (type, id, payload) in chunks)
        {
            var header = new byte[76];
            Encoding.ASCII.GetBytes(type.PadRight(4).AsSpan(0, 4), header.AsSpan(0, 4));
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4, 4), (uint)(76 + payload.Length));
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16BigEndian(header.AsSpan(8, 2), id);
            ms.Write(header);
            ms.Write(payload);
        }
        return ms.ToArray();
    }

    [Theory]
    [InlineData(75, null)]
    [InlineData(75, true)]
    [InlineData(96, false)]
    public void AwayLotLocks_CommunityEditingAllowsSavingEvenAfterTravel(int house, bool? away)
    {
        var editor = AwayLotLocks.Compute(house, 5, simlessBuildMode: true, away);
        Assert.False(editor.BuyBuildLocked);
        Assert.False(editor.LotSaveDisabled);

        var visit = AwayLotLocks.Compute(house, 5, simlessBuildMode: false, awayFlag: true);
        Assert.True(visit.BuyBuildLocked);
        Assert.True(visit.LotSaveDisabled);
    }

    [Fact]
    public void AwayLotLocks_ReturnNeighborhoodMode_ReturnsHomeNeighborhoodUnlessSimlessOrMagicResident()
    {
        Assert.Equal(1, AwayLotLocks.ReturnNeighborhoodMode(96, homeHouse: 5, simlessBuildMode: false, lastNeighborhoodMode: 1));
        Assert.Equal(4, AwayLotLocks.ReturnNeighborhoodMode(96, homeHouse: 5, simlessBuildMode: false, lastNeighborhoodMode: 4));
        Assert.Equal(1, AwayLotLocks.ReturnNeighborhoodMode(21, homeHouse: 5, simlessBuildMode: false, lastNeighborhoodMode: 1));
        Assert.Equal(1, AwayLotLocks.ReturnNeighborhoodMode(40, homeHouse: 5, simlessBuildMode: false, lastNeighborhoodMode: 1));
        Assert.Equal(1, AwayLotLocks.ReturnNeighborhoodMode(81, homeHouse: 5, simlessBuildMode: false, lastNeighborhoodMode: 1));

        Assert.Equal(7, AwayLotLocks.ReturnNeighborhoodMode(96, homeHouse: 90, simlessBuildMode: false, lastNeighborhoodMode: 7));
        Assert.Equal(1, AwayLotLocks.ReturnNeighborhoodMode(21, homeHouse: 5, simlessBuildMode: false, lastNeighborhoodMode: 7));

        Assert.Equal(2, AwayLotLocks.ReturnNeighborhoodMode(21, homeHouse: null, simlessBuildMode: true, lastNeighborhoodMode: 2));
        Assert.Equal(3, AwayLotLocks.ReturnNeighborhoodMode(40, homeHouse: null, simlessBuildMode: true, lastNeighborhoodMode: 3));
        Assert.Equal(5, AwayLotLocks.ReturnNeighborhoodMode(81, homeHouse: null, simlessBuildMode: true, lastNeighborhoodMode: 5));
        Assert.Equal(7, AwayLotLocks.ReturnNeighborhoodMode(96, homeHouse: null, simlessBuildMode: true, lastNeighborhoodMode: 7));
        Assert.Equal(7, AwayLotLocks.ReturnNeighborhoodMode(96, homeHouse: 5, simlessBuildMode: true, lastNeighborhoodMode: 7));
    }

    [InstalledFact]
    public void OriginalUIStrings_AwayLeaveWithoutSavingConfirmation_ReadsLiveIffStringsForAllAwayZones()
    {
        var gameDir = E2E.E2EHarness.RequireGameDir();

        var content = new GameContent(gameDir);
        var strings = new OriginalUIStrings(content);

        var (dtTitle, dtMessage) = strings.AwayLeaveWithoutSavingConfirmation(21, lotTransitInfo: 0);
        Assert.Equal("Leaving?", dtTitle);
        Assert.Contains("Downtown", dtMessage);
        Assert.Contains("taxi", dtMessage);

        var (vacTitle, vacMessage) = strings.AwayLeaveWithoutSavingConfirmation(40, lotTransitInfo: 0);
        Assert.Equal("Leaving?", vacTitle);
        Assert.Contains("Vacation Island", vacMessage);

        var (otTitle, otMessage) = strings.AwayLeaveWithoutSavingConfirmation(70, lotTransitInfo: 0);
        Assert.Equal("Leaving?", otTitle);
        Assert.Contains("Old Town Shuttle", otMessage);

        var (stTitle, stMessage) = strings.AwayLeaveWithoutSavingConfirmation(81, lotTransitInfo: 0);
        Assert.Equal("Leaving?", stTitle);
        Assert.Contains("Studio Town", stMessage);

        var (mtPhoneTitle, mtPhoneMessage) = strings.AwayLeaveWithoutSavingConfirmation(96, lotTransitInfo: 1);
        Assert.Equal("Leaving?", mtPhoneTitle);
        Assert.Contains("Magic Town", mtPhoneMessage);
        Assert.Contains("pay phone", mtPhoneMessage);

        var (mtHoleTitle, mtHoleMessage) = strings.AwayLeaveWithoutSavingConfirmation(96, lotTransitInfo: 0);
        Assert.Equal("Leaving?", mtHoleTitle);
        Assert.Contains("Magic Town", mtHoleMessage);
        Assert.Contains("Hole in the Ground", mtHoleMessage);
    }

    [InstalledFact]
    public void FireplaceAgainstCutawayOrLoweredWall_NeverShowsLoweredJunctionCapInFront()
    {
        var gameDir = LocateGameDirectory();
        var house07 = gameDir is null ? null : Path.Combine(gameDir, "TemplateUserData", "UserData", "Houses", "House07.iff");
        if (house07 is not null && !File.Exists(house07))
            house07 = Path.Combine(gameDir!, "UserData", "Houses", "House07.iff");
        Assert.NotNull(gameDir);
        Assert.NotNull(house07);
        TestGameLocator.RequireFile(house07);

        var boot = WorldBootstrap.Load(gameDir, house07);
        var group = boot.World.ObjectGroupFactory!(unchecked((int)0x5D6B538Au));
        Assert.NotNull(group);
        Assert.NotEmpty(group!);
        boot.World.FaceCreatedObject(group![0], group, 6);
        var destination = new ObjectPosition(28 * 16 + 8, 27 * 16 + 8, 1);
        Assert.True(boot.World.CanPlaceObjectFromEditor(group[0], destination, out var refObj, out var refSlot));
        boot.World.PlaceCreatedObjectFromEditor(group[0], destination, refObj, refSlot);
        var fireplaceIds = group.Select(m => (int)m.Id).ToHashSet();

        var tempDir = Path.Combine(Path.GetTempPath(), "sims-fireplace-junction-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var rev = 1L;
            foreach (var orientation in new[] { 3, 0, 1, 2 })
            foreach (var mode in new[] { "cutaway", "down" })
            {
                var scenePath = SceneExporter.Export(
                    boot.Lot,
                    boot.World,
                    boot.Registry,
                    gameDir,
                    tempDir,
                    house: 7,
                    revision: rev++,
                    viewLevel: 1,
                    wallMode: mode,
                    cameraOrientation: orientation,
                    cutawayTile: mode == "cutaway" ? (29, 27) : null,
                    cutawayZoom: 2);

                var (scene, pixels) = LotScene.Load(scenePath);
                foreach (var (zoom, scale) in new[] { (LotZoom.Far, 0.5f), (LotZoom.Medium, 1f), (LotZoom.Near, 2f) })
                {
                    var fireplaceDepth = new Dictionary<(int X, int Y), float>();
                    foreach (var sprite in scene.Sprites)
                    {
                        if (sprite.ObjectID is not int oid || !fireplaceIds.Contains(oid) || sprite.DepthTexture is null)
                            continue;
                        var img = sprite.Image(zoom);
                        var texIdx = img?.Texture ?? sprite.Texture;
                        var depthIdx = img?.DepthTexture ?? sprite.DepthTexture.Value;
                        var tex = scene.Textures[texIdx];
                        var rgba = pixels[texIdx];
                        var d8 = pixels[depthIdx];
                        var near = sprite.DepthNear!.Value;
                        var far = sprite.DepthFar!.Value;
                        var baseX = (int)MathF.Round((sprite.X + (img?.X ?? 0f)) * scale);
                        var baseY = (int)MathF.Round((sprite.Y + (img?.Y ?? 0f)) * scale);
                        for (var ry = 0; ry < tex.Height; ry++)
                        for (var rx = 0; rx < tex.Width; rx++)
                        {
                            var sx = sprite.Flip ? tex.Width - 1 - rx : rx;
                            var idx = ry * tex.Width + sx;
                            if (rgba[idx * 4 + 3] < 200 || d8[idx] == byte.MaxValue) continue;
                            var z = near + (far - near) * (d8[idx] / 254f);
                            var key = (baseX + rx, baseY + ry);
                            if (!fireplaceDepth.TryGetValue(key, out var cur) || z < cur)
                                fireplaceDepth[key] = z;
                        }
                    }

                        if (orientation == 3)
                        Assert.NotEmpty(fireplaceDepth);

                    var overlappedDownJunctions = 0;
                    var farCornerSeamPixels = 0;
                    foreach (var sprite in scene.Sprites)
                    {
                        if (sprite.Junction is not { Down: true } || sprite.DepthTexture is null)
                            continue;
                        var img = sprite.Image(zoom);
                        var texIdx = img?.Texture ?? sprite.Texture;
                        var depthIdx = img?.DepthTexture ?? sprite.DepthTexture.Value;
                        var tex = scene.Textures[texIdx];
                        var rgba = pixels[texIdx];
                        var d8 = pixels[depthIdx];
                        var near = sprite.DepthNear!.Value;
                        var far = sprite.DepthFar!.Value;
                        var baseX = (int)MathF.Round((sprite.X + (img?.X ?? 0f)) * scale);
                        var baseY = (int)MathF.Round((sprite.Y + (img?.Y ?? 0f)) * scale);
                        for (var ry = 0; ry < tex.Height; ry++)
                        for (var rx = 0; rx < tex.Width; rx++)
                        {
                            var idx = ry * tex.Width + rx;
                            if (rgba[idx * 4 + 3] < 200)
                            {
                                Assert.Equal(byte.MaxValue, d8[idx]);
                                continue;
                            }
                            Assert.NotEqual(byte.MaxValue, d8[idx]);
                            var key = (baseX + rx, baseY + ry);
                            if (!fireplaceDepth.TryGetValue(key, out var fpZ)) continue;
                            overlappedDownJunctions++;
                            var juncZ = near + (far - near) * (d8[idx] / 254f);
                            if (orientation == 3 && juncZ <= fpZ)
                            {
                                Assert.True(zoom == LotZoom.Far && fpZ - juncZ < 0.0005f,
                                    $"Lowered junction ({sprite.Junction.X},{sprite.Junction.Y}) bled over fireplace at orient={orientation} mode={mode} zoom={zoom}: juncZ={juncZ} <= fpZ={fpZ}");
                                farCornerSeamPixels++;
                            }
                        }
                    }

                    if (orientation == 3)
                    {
                        Assert.True(farCornerSeamPixels <= (zoom == LotZoom.Far ? 4 : 0),
                            $"Unexpected farCornerSeamPixels={farCornerSeamPixels} at zoom={zoom}");
                        Assert.True(overlappedDownJunctions > 0);
                    }
                }
            }
        }
        finally
        {
            DeleteTempTree(tempDir);
        }
    }

    [InstalledFact]
    public void DoorsAndWindowsOnWalls_NeverShowSameWallBleedOrBackSidePunchThrough()
    {
        var gameDir = LocateGameDirectory();
        var house07 = gameDir is null ? null : Path.Combine(gameDir, "TemplateUserData", "UserData", "Houses", "House07.iff");
        if (house07 is not null && !File.Exists(house07))
            house07 = Path.Combine(gameDir!, "UserData", "Houses", "House07.iff");
        Assert.NotNull(gameDir);
        Assert.NotNull(house07);
        TestGameLocator.RequireFile(house07);

        var boot = WorldBootstrap.Load(gameDir, house07);
        var portalsByTile = new Dictionary<(int X, int Y), List<(int Id, bool IsDoor)>>();
        foreach (var item in boot.World.WalkOrder)
        {
            if (item is XPerson || item.Position.Height != 1) continue;
            var flags2 = unchecked((ushort)item[ObjectData.FlagField2]);
            if ((flags2 & 0xc000) == 0) continue;
            var key = (item.Position.X >> 4, item.Position.Y >> 4);
            if (!portalsByTile.TryGetValue(key, out var list))
                portalsByTile[key] = list = [];
            list.Add((item.Id, (flags2 & 0x8000) != 0));
        }
        Assert.NotEmpty(portalsByTile);

        var tempDir = Path.Combine(Path.GetTempPath(), "sims-door-wall-depth-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            var rev = 1L;
            foreach (var orientation in new[] { 0, 1, 2, 3 })
            {
                var scenePath = SceneExporter.Export(
                    boot.Lot,
                    boot.World,
                    boot.Registry,
                    gameDir,
                    tempDir,
                    house: 7,
                    revision: rev++,
                    viewLevel: 1,
                    wallMode: "up",
                    cameraOrientation: orientation);

                var (scene, pixels) = LotScene.Load(scenePath);
                foreach (var (zoom, scale) in new[] { (LotZoom.Far, 0.5f), (LotZoom.Medium, 1f), (LotZoom.Near, 2f) })
                {
                    var objectDepths = new Dictionary<int, Dictionary<(int X, int Y), float>>();
                    foreach (var sprite in scene.Sprites)
                    {
                        if (sprite.ObjectID is not int oid || sprite.DepthTexture is null) continue;
                        var img = sprite.Image(zoom);
                        var texIdx = img?.Texture ?? sprite.Texture;
                        var depthIdx = img?.DepthTexture ?? sprite.DepthTexture.Value;
                        var tex = scene.Textures[texIdx];
                        var rgba = pixels[texIdx];
                        var d8 = pixels[depthIdx];
                        var near = sprite.DepthNear!.Value;
                        var far = sprite.DepthFar!.Value;
                        var baseX = (int)MathF.Round((sprite.X + (img?.X ?? 0f)) * scale);
                        var baseY = (int)MathF.Round((sprite.Y + (img?.Y ?? 0f)) * scale);
                        if (!objectDepths.TryGetValue(oid, out var map))
                            objectDepths[oid] = map = [];
                        for (var ry = 0; ry < tex.Height; ry++)
                        for (var rx = 0; rx < tex.Width; rx++)
                        {
                            var sx = sprite.Flip ? tex.Width - 1 - rx : rx;
                            var idx = ry * tex.Width + sx;
                            if (rgba[idx * 4 + 3] < 200 || d8[idx] == byte.MaxValue) continue;
                            var z = near + (far - near) * (d8[idx] / 254f);
                            var key = (baseX + rx, baseY + ry);
                            if (!map.TryGetValue(key, out var cur) || z < cur)
                                map[key] = z;
                        }
                    }

                    var checkedPortals = 0;
                    foreach (var sprite in scene.Sprites)
                    {
                        if (sprite.Wall is not { Level: 1, Edge: null } wall || sprite.DepthTexture is null)
                            continue;
                        var frontTile = (wall.X, wall.Y);
                        var backTile = wall.Direction switch
                        {
                            0 => (wall.X - 1, wall.Y),
                            1 => (wall.X, wall.Y - 1),
                            2 => (wall.X + 1, wall.Y),
                            _ => (wall.X, wall.Y + 1),
                        };
                        if (!portalsByTile.TryGetValue(frontTile, out var frontPortals) ||
                            !portalsByTile.TryGetValue(backTile, out var backPortals))
                            continue;

                        var img = sprite.Image(zoom);
                        var texIdx = img?.Texture ?? sprite.Texture;
                        var depthIdx = img?.DepthTexture ?? sprite.DepthTexture.Value;
                        var tex = scene.Textures[texIdx];
                        var rgba = pixels[texIdx];
                        var d8 = pixels[depthIdx];
                        var near = sprite.DepthNear!.Value;
                        var far = sprite.DepthFar!.Value;
                        var baseX = (int)MathF.Round((sprite.X + (img?.X ?? 0f)) * scale);
                        var baseY = (int)MathF.Round((sprite.Y + (img?.Y ?? 0f)) * scale);

                        foreach (var (frontId, isDoor) in frontPortals)
                        {
                            if (!objectDepths.TryGetValue(frontId, out var frontMap)) continue;
                            checkedPortals++;
                            var bleed = 0;
                            for (var ry = 0; ry < tex.Height; ry++)
                            for (var rx = 0; rx < tex.Width; rx++)
                            {
                                var idx = ry * tex.Width + rx;
                                if (rgba[idx * 4 + 3] < 200 || d8[idx] == byte.MaxValue) continue;
                                if (!frontMap.TryGetValue((baseX + rx, baseY + ry), out var frontZ)) continue;
                                var wallZ = near + (far - near) * (d8[idx] / 254f);
                                if (wallZ <= frontZ) bleed++;
                            }
                            Assert.True(bleed == 0,
                                $"Wall ({wall.X},{wall.Y},dir={wall.Direction}) bled over {(isDoor ? "door" : "window")} #{frontId} on {bleed}px at orient={orientation} zoom={zoom}");
                        }

                        foreach (var (backId, isDoor) in backPortals)
                        {
                            if (!objectDepths.TryGetValue(backId, out var backMap)) continue;
                            var punchThrough = 0;
                            var maxDelta = 0f;
                            (int Rx, int Ry, byte WallD8) worst = default;
                            for (var ry = 0; ry < tex.Height; ry++)
                            for (var rx = 0; rx < tex.Width; rx++)
                            {
                                var idx = ry * tex.Width + rx;
                                if (rgba[idx * 4 + 3] < 200 || d8[idx] == byte.MaxValue) continue;
                                if (!backMap.TryGetValue((baseX + rx, baseY + ry), out var backZ)) continue;
                                var wallZ = near + (far - near) * (d8[idx] / 254f);
                                if (backZ < wallZ)
                                {
                                    punchThrough++;
                                    if (wallZ - backZ > maxDelta)
                                    {
                                        maxDelta = wallZ - backZ;
                                        worst = (rx, ry, d8[idx]);
                                    }
                                }
                            }
                            Assert.True(punchThrough == 0,
                                $"Back {(isDoor ? "door" : "window")} #{backId} punched through wall ({wall.X},{wall.Y},dir={wall.Direction}) on {punchThrough}px (maxDelta={maxDelta:F6} at rx={worst.Rx},ry={worst.Ry},wallD8={worst.WallD8}) at orient={orientation} zoom={zoom}");
                        }
                    }

                    Assert.True(checkedPortals >= 6, $"Expected >=6 checked portals at orient={orientation} zoom={zoom}, got {checkedPortals}");
                }
            }
        }
        finally
        {
            DeleteTempTree(tempDir);
        }
    }

    private static byte[] BuildFarArchive(params (string Name, byte[] Bytes)[] entries)
    {
        using var data = new MemoryStream();
        using var writer = new BinaryWriter(data);
        writer.Write("FAR!byAZ"u8);
        writer.Write(1u);
        writer.Write(0u);
        var offsets = new int[entries.Length];
        for (var i = 0; i < entries.Length; i++)
        {
            offsets[i] = (int)data.Position;
            writer.Write(entries[i].Bytes);
        }

        var manifest = (int)data.Position;
        writer.Write((uint)entries.Length);
        for (var i = 0; i < entries.Length; i++)
        {
            writer.Write((uint)entries[i].Bytes.Length);
            writer.Write((uint)entries[i].Bytes.Length);
            writer.Write((uint)offsets[i]);
            var nameBytes = Encoding.Latin1.GetBytes(entries[i].Name);
            writer.Write((uint)nameBytes.Length);
            writer.Write(nameBytes);
        }

        data.Position = 12;
        writer.Write((uint)manifest);
        return data.ToArray();
    }

    private static byte[] BuildTestWallSpr1(int frameCount, uint paltId, byte colorIndex)
    {
        var headerSize = 12 + frameCount * 4;
        var builder = new ChunkBuilder().U32(504).U32((uint)frameCount).U32(paltId);
        for (var i = 0; i < frameCount; i++) builder.U32((uint)headerSize);
        return builder
            .U16(0).U16(0).U16(2).U16(2)
            .U8(4).U8(0).U8(2).U8(2).U8(colorIndex).U8(colorIndex).U8(5).U8(0)
            .ToArray();
    }

    private static byte[] BuildTestWll(string name, string price)
    {
        var palt = new ChunkBuilder().U32(1).U32(2).U32(0).U32(0).Raw([10, 20, 30, 60, 140, 210]).ToArray();
        var str = new ChunkBuilder().S16(-3).S16(3)
            .U8(1).CString(name).CString("")
            .U8(1).CString(price).CString("")
            .U8(1).CString("Custom wall description").CString("")
            .ToArray();
        return ChunkBuilder.File(
            ("STR#", 0, str),
            ("PALT", 1537, palt),
            ("SPR#", 1, BuildTestWallSpr1(4, paltId: 1537, colorIndex: 1)),
            ("SPR#", 1793, BuildTestWallSpr1(4, paltId: 1537, colorIndex: 1)),
            ("SPR#", 2049, BuildTestWallSpr1(4, paltId: 1537, colorIndex: 1)));
    }

    [Fact]
    public void WallpaperCatalogAndWallCatalogPage_SurviveCorruptWll_DiscoverFarAndDownloads_AndRoundTripWalm()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sims-wave17-wll-{Guid.NewGuid():N}");
        var gameRoot = Path.Combine(tempRoot, "game");
        var wallsDir = Path.Combine(gameRoot, "GameData", "Walls");
        var downloadsDir = Path.Combine(gameRoot, "Downloads", "CustomWalls");
        var ep1Dir = Path.Combine(gameRoot, "ExpansionPack");
        var sessionDir = Path.Combine(tempRoot, "session");
        Directory.CreateDirectory(wallsDir);
        Directory.CreateDirectory(downloadsDir);
        Directory.CreateDirectory(ep1Dir);
        Directory.CreateDirectory(sessionDir);

        try
        {
            var basePalt = new ChunkBuilder().U32(1).U32(2).U32(0).U32(0).Raw([10, 20, 30, 200, 190, 180]).ToArray();
            var buildStrings = new ChunkBuilder().S16(-3).S16(3)
                .U8(1).CString("4").CString("")
                .U8(1).CString("Drywall").CString("")
                .U8(1).CString("Drywall desc").CString("");
            File.WriteAllBytes(
                Path.Combine(gameRoot, "GameData", "Build.iff"),
                ChunkBuilder.File(("STR#", 0x83, buildStrings.ToArray())));
            File.WriteAllBytes(
                Path.Combine(gameRoot, "GameData", "walls.iff"),
                ChunkBuilder.File(
                    ("PALT", 1, basePalt),
                    ("SPR#", 2, BuildTestWallSpr1(4, paltId: 1, colorIndex: 1)),
                    ("SPR#", 1793, BuildTestWallSpr1(4, paltId: 1, colorIndex: 1)),
                    ("SPR#", 2049, BuildTestWallSpr1(4, paltId: 1, colorIndex: 1))));

            File.WriteAllBytes(Path.Combine(wallsDir, "00_corrupt_empty.wll"), []);
            File.WriteAllBytes(Path.Combine(wallsDir, "01_corrupt_header.wll"), [1, 2, 3, 4, 5]);
            File.WriteAllBytes(Path.Combine(downloadsDir, "cc_brick.wll"), BuildTestWll("CC Brick", "7"));
            File.WriteAllBytes(
                Path.Combine(ep1Dir, "ExpansionPack.far"),
                BuildFarArchive(("Walls/ep1_stucco.wll", BuildTestWll("EP1 Stucco", "9"))));

            var catalog = WallpaperCatalog.Open(gameRoot);
            Assert.Equal(4, catalog.Price(1));
            var dynamicEntries = WallpaperCatalog.DynamicEntries(gameRoot);
            Assert.Contains(dynamicEntries, e => e.FileName.Equals("cc_brick.wll", StringComparison.OrdinalIgnoreCase) && catalog.Price(e.PatternId) == 7);
            Assert.Contains(dynamicEntries, e => e.FileName.Equals("ep1_stucco.wll", StringComparison.OrdinalIgnoreCase) && catalog.Price(e.PatternId) == 9);

            var pageJson = JsonSerializer.SerializeToElement(WallCatalogPage.Page(gameRoot, language: 1, offset: 0, count: 16, sessionDir));
            Assert.Equal(3, pageJson.GetProperty("total").GetInt32());
            var names = pageJson.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToArray();
            Assert.Contains("Drywall", names);
            Assert.Contains("CC Brick", names);
            Assert.Contains("EP1 Stucco", names);

            var emptyLot = new IffFile(ChunkBuilder.File(("STR#", 1, buildStrings.ToArray())), "lot.iff");
            var walmType = ResourceType.Parse("WALm");
            var mappedLot = SceneExporter.WriteLotMaterialMap(
                emptyLot,
                walmType,
                "mLAW",
                new Dictionary<ushort, string>
                {
                    [256] = "cc_brick.wll",
                    [257] = "ep1_stucco.wll",
                });
            var readBack = SceneExporter.ReadLotMaterialMap(mappedLot, walmType);
            Assert.Equal("cc_brick.wll", readBack[256]);
            Assert.Equal("ep1_stucco.wll", readBack[257]);

            var realGame = LocateGameDirectory();
            if (realGame is not null && File.Exists(Path.Combine(realGame, "ExpansionPack", "ExpansionPack.far")))
            {
                var realPage = JsonSerializer.SerializeToElement(WallCatalogPage.Page(realGame, language: 1, offset: 0, count: 8, sessionDir));
                Assert.True(realPage.GetProperty("total").GetInt32() > 250);
            }
        }
        finally
        {
            DeleteTempTree(tempRoot);
        }
    }

    [Fact]
    public void CustomSkinsDiscovery_FindsNestedSubfoldersToneSuffixedSuitsToneNeutralMeshTexturesAndTrailingComments()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sims-wave17-skins-{Guid.NewGuid():N}");
        var nestedSkins = Path.Combine(tempRoot, "GameData", "Skins", "CreatorPack");
        Directory.CreateDirectory(nestedSkins);

        try
        {
            var cmxText =
                "  // Creator pack header\r\n" +
                "  VERSION 300  \r\n" +
                "0\r\n" +
                "5\r\n" +
                "c801falgt_toned\r\n0\r\n0\r\n1\r\nHEAD\r\nxskin-c801fa_toned-HEAD-HEAD\r\n0\r\n0\r\n" +
                "c802ua_uni\r\n0\r\n0\r\n1\r\nHEAD\r\nxskin-c802ua_uni-HEAD-HEAD\r\n0\r\n0\r\n" +
                "c803fa_notone\r\n0\r\n0\r\n1\r\nHEAD\r\nxskin-c803fa_notone-HEAD-HEAD\r\n0\r\n0\r\n" +
                "b801fafitlgt_dress\r\n0\r\n0\r\n1\r\nPELVIS\r\nxskin-b801fafit_dress-PELVIS-BODY\r\n0\r\n0\r\n" +
                "b802fafit_base\r\n0\r\n0\r\n1\r\nPELVIS\r\nxskin-b802fafit_base-PELVIS-BODY\r\n0\r\n0\r\n" +
                "0\r\n" +
                "// trailing creator credit comment\r\n";
            File.WriteAllText(Path.Combine(nestedSkins, "creator_pack.cmx"), cmxText, Encoding.Latin1);

            var sknText = "xskin-c803fa_notone-HEAD-HEAD\r\nUniquePaintedFace\r\n0\r\n0\r\n0\r\n0\r\n0\r\n0\r\n";
            File.WriteAllText(Path.Combine(nestedSkins, "xskin-c803fa_notone-HEAD-HEAD.skn"), sknText, Encoding.Latin1);

            foreach (var bmp in new[]
            {
                "C801falgt_toned",
                "C802ualgt_uni",
                "UniquePaintedFace",
                "B801fafitlgt_dress",
                "B802fafitdrk_base",
            })
            {
                File.WriteAllBytes(Path.Combine(nestedSkins, bmp + ".bmp"), []);
            }

            var catalogLgt = HouseholdAppearance.Catalog(tempRoot, new ObjectRegistry(), "f", "adult", "lgt");
            var headIdsLgt = catalogLgt.Heads.Select(h => h.Id).ToArray();
            Assert.Contains("c801falgt_toned|C801falgt_toned", headIdsLgt);
            Assert.Contains("c802ua_uni|C802ualgt_uni", headIdsLgt);
            Assert.Contains("c803fa_notone|UniquePaintedFace", headIdsLgt);
            Assert.Contains("b801fafitlgt_dress|B801fafitlgt_dress", catalogLgt.Bodies.Select(b => b.Id));

            var catalogDrk = HouseholdAppearance.Catalog(tempRoot, new ObjectRegistry(), "f", "adult", "drk");
            Assert.DoesNotContain(catalogDrk.Heads, h => h.Id.StartsWith("c801falgt_toned|", StringComparison.OrdinalIgnoreCase));
            Assert.Contains("c803fa_notone|UniquePaintedFace", catalogDrk.Heads.Select(h => h.Id));
        }
        finally
        {
            DeleteTempTree(tempRoot);
        }
    }

    [Fact]
    public void AutomaticUiScalePlayOptionsAndHiDpiPieHead_ScaleCleanlyAndRemainUnclipped()
    {
        Assert.Equal(1.15f, OriginalUIScalingLayout.AutomaticUIScale(1280, 960, 1.0f), 3);
        Assert.Equal(2.0f, OriginalUIScalingLayout.AutomaticUIScale(1600, 1200, 2.0f), 3);
        Assert.True(OriginalUIScalingLayout.AutomaticUIScale(2560, 1440, 1.0f) >= 1.70f);
        Assert.True(OriginalUIScalingLayout.AutomaticUIScale(3840, 2160, 1.0f) >= 2.50f);

        Assert.True(OriginalOptionsPanelOverlay.PlayOption.Fullscreen.IsImplemented());

        var opts = new OriginalOptionsPanelOverlay.PlayOptionsState
        {
            Fullscreen = false,
            UIScale = 1.75f,
        };
        opts = OriginalOptionsPanelOverlay.PlayOption.Fullscreen.Toggled(opts);
        Assert.True(opts.Fullscreen);
        var json = JsonSerializer.Serialize(opts);
        var roundTripped = JsonSerializer.Deserialize<OriginalOptionsPanelOverlay.PlayOptionsState>(json);
        Assert.True(roundTripped.Fullscreen);
        Assert.Equal(1.75f, roundTripped.UIScale);

        var lotOffset = new Vector3(20f, 0.5f, 20f);
        var positions = new[]
        {
            lotOffset + new Vector3(-0.08f, -0.10f,  0.08f),
            lotOffset + new Vector3( 0.08f, -0.10f,  0.08f),
            lotOffset + new Vector3( 0.00f,  0.10f,  0.08f),
            lotOffset + new Vector3(-0.08f, -0.10f, -0.08f),
            lotOffset + new Vector3( 0.08f, -0.10f, -0.08f),
            lotOffset + new Vector3( 0.00f,  0.10f, -0.08f),
        };
        var normals = Enumerable.Repeat(Vector3.UnitZ, positions.Length).ToArray();
        var uvs = Enumerable.Repeat(new Vector2(0.5f, 0.5f), positions.Length).ToArray();
        var onHead = Enumerable.Repeat(true, positions.Length).ToArray();
        var faces = new[] { (0, 1, 2), (3, 4, 5) };
        var tex = BitmapCodec.Write(2, 2,
        [
            210, 150, 120, 255,  210, 150, 120, 255,
            210, 150, 120, 255,  210, 150, 120, 255,
        ]);
        var mesh = new AvatarSceneGeometry.PosedHeadMesh(positions, normals, uvs, onHead, faces, tex);

        const int hiDpiSize = SimPortrait.PieHeadWidth * 2;
        var hiDpi = SimPortrait.PieHeadPreview([mesh], -45f, 35f, resolutionScale: 2);
        Assert.Equal(hiDpiSize * hiDpiSize * 4, hiDpi.Length);
        for (var i = 0; i < hiDpiSize; i++)
        {
            Assert.Equal(0, hiDpi[(0 * hiDpiSize + i) * 4 + 3]);
            Assert.Equal(0, hiDpi[((hiDpiSize - 1) * hiDpiSize + i) * 4 + 3]);
            Assert.Equal(0, hiDpi[(i * hiDpiSize + 0) * 4 + 3]);
            Assert.Equal(0, hiDpi[(i * hiDpiSize + (hiDpiSize - 1)) * 4 + 3]);
        }
    }

    [InstalledFact]
    public void SavedLotLoader_RecoversMissingMultiTileObjectsInFieldCodedObjm0x49_OnEmptyLotEditAndEvict()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir();

        var house07Src = Path.Combine(gameDir, "TemplateUserData", "Houses", "House07.iff");
        if (!File.Exists(house07Src))
            house07Src = Path.Combine(gameDir, "UserData", "Houses", "House07.iff");
        TestGameLocator.RequireFile(house07Src);

        var (tempRoot, profile, _) = CreateIsolatedProfile(gameDir, 7);
        try
        {
            var userData = Path.Combine(profile, "UserData");
            var lotPath = Path.Combine(userData, "Houses", "House07.iff");
            File.Copy(house07Src, lotPath, overwrite: true);

            var registry = ObjectRegistry.Scan(gameDir, Path.Combine(userData, "Characters"));
            var library = GlobalLibrary.Open(gameDir);
            var lot = IffFile.Open(lotPath);
            var world = SavedLotObjectLoader.Load(lot, registry, library);

            const uint missingMultiTileLeadGuid = 0xDEADBEE1u;
            const uint missingMultiTilePartGuid = 0xDEADBEE2u;
            short leadTypeIdx = world.RegisterSavedObjectType(
                new ObjectTypeEntry(missingMultiTileLeadGuid, 0, 0, 0, 4, "Missing CC Sofa - Lead", 0),
                ObjectClass.MultiTileObject,
                null);
            short partTypeIdx = world.RegisterSavedObjectType(
                new ObjectTypeEntry(missingMultiTilePartGuid, 0, 0, 0, 4, "Missing CC Sofa - Sub", 0),
                ObjectClass.MultiTileObject,
                null);

            var leadDef = new short[XObject.DefinitionCount];
            leadDef[(int)ObjdField.Type] = 4;
            leadDef[(int)ObjdField.MasterId] = 1;
            leadDef[(int)ObjdField.SubIndex] = 0;
            leadDef[(int)ObjdField.MtLeadObject] = 1;
            leadDef[(int)ObjdField.Guid1] = unchecked((short)0xBEE1);
            leadDef[(int)ObjdField.Guid2] = unchecked((short)0xDEAD);

            var partDef = (short[])leadDef.Clone();
            partDef[(int)ObjdField.SubIndex] = 1;
            partDef[(int)ObjdField.MtLeadObject] = 0;
            partDef[(int)ObjdField.Guid1] = unchecked((short)0xBEE2);

            short leadId = checked((short)(world.Objects.Keys.DefaultIfEmpty((short)140).Max() + 1));
            short partId = checked((short)(leadId + 1));

            var leadObj = new XObject(leadId, leadDef, 4)
            {
                RuntimeClass = ObjectClass.MultiTileObject,
                Position = new ObjectPosition(20 * 16 + 8, 20 * 16 + 8, 1),
                SavedMultiTileState = new MultiTileState(1, 0, 0, 20, 20, 0, leadId, null),
                MultiTileMasterId = 0,
                TypeRecord = new TypeRecord(unchecked((int)missingMultiTileLeadGuid)) { ObjectType = 4, SubIndex = 0, Name = "Missing CC Sofa - Lead" },
            };
            var partObj = new XObject(partId, partDef, 4)
            {
                RuntimeClass = ObjectClass.MultiTileObject,
                Position = new ObjectPosition(21 * 16 + 8, 20 * 16 + 8, 1),
                SavedMultiTileState = new MultiTileState(0, 0, 0, 21, 20, 0, leadId, null),
                MultiTileMasterId = leadId,
                TypeRecord = new TypeRecord(unchecked((int)missingMultiTilePartGuid)) { ObjectType = 4, SubIndex = 1, Name = "Missing CC Sofa - Sub" },
            };
            world.Add(leadObj);
            world.Add(partObj);
            Assert.Equal(leadTypeIdx, leadTypeIdx);
            Assert.Equal(partTypeIdx, partTypeIdx);

            var baseSaved = world.SavedLotObjects!;
            var upgradedSeed = PersistWriter.Start(false, 0x49, "MjbO");
            upgradedSeed.WriteCodingFlag(true);
            upgradedSeed.Int16(0);
            upgradedSeed.BeginBlock();
            upgradedSeed.Int16(baseSaved.Object0xA8);
            upgradedSeed.Int32(baseSaved.ObjectList0x38.Count);
            foreach (var v in baseSaved.ObjectList0x38) upgradedSeed.Int16(v);
            upgradedSeed.String(baseSaved.Name ?? string.Empty);
            var lot0x49Seed = lot.WithChunkDataResized(ResourceType.Parse("ObjM"), 1, upgradedSeed.ToArray());
            var headerOnly = LotObjects.Read(lot0x49Seed, lot0x49Seed.OfType(ResourceType.Parse("ObjM")).Single());
            var upgradedBytes = LotObjects.Write(
                headerOnly,
                swap: false,
                "MjbO",
                ti => world.SavedObjectClasses[ti],
                objects: baseSaved.Objects);
            var lot0x49 = lot.WithChunkDataResized(ResourceType.Parse("ObjM"), 1, upgradedBytes);
            world.SavedLotObjects = LotObjects.Read(
                lot0x49,
                lot0x49.OfType(ResourceType.Parse("ObjM")).Single(),
                ObjectTypeTable.Read(lot0x49, lot0x49.OfType(ResourceType.Parse("objt")).Single()),
                guid => registry.Find(guid)?.Definition,
                decodeUnknownAsObject: true);

            var (savedWithMissingCc, _) = world.WriteSavedLotObjectsTo(lot0x49);
            File.WriteAllBytes(lotPath, savedWithMissingCc.Bytes.ToArray());

            var reloadedForEvict = SavedLotObjectLoader.Load(IffFile.Open(lotPath), registry, library);
            Assert.NotNull(reloadedForEvict.ObjectById(leadId));
            Assert.NotNull(reloadedForEvict.ObjectById(partId));
            var (resavedWithoutStrip, _) = reloadedForEvict.WriteSavedLotObjectsTo(IffFile.Open(lotPath));
            Assert.True(resavedWithoutStrip.Bytes.Length > 0);

            var boot = WorldBootstrap.Load(
                gameDir,
                lotPath,
                lotKey: 7,
                userDataPath: userData,
                existingRegistry: registry,
                stripMissingObjects: true);
            Assert.Null(boot.World.ObjectById(leadId));
            Assert.Null(boot.World.ObjectById(partId));
            Assert.NotNull(boot.LotMigration);
            Assert.Contains(boot.LotMigration!.RemovedObjects, r => r.ObjectId == leadId);
        }
        finally
        {
            DeleteTempTree(tempRoot);
        }
    }

    [Fact]
    public void PuddleAndMenuSubstitution_ExpandsNameAttribAndAttribFromObjectAttributesAndResolvesPetDisplayName()
    {
        var world = new SimulationWorld();

        var actorDef = new short[XObject.DefinitionCount];
        actorDef[(int)ObjdField.Type] = XPerson.PersonType;
        var actor = new XPerson(10, actorDef, 4)
        {
            Name = "user00010",
            TypeRecord = new TypeRecord(0x10000010) { ObjectType = 2, CatalogName = "Claire", Name = "User00010 - Claire" },
        };

        var dogDef = new short[XObject.DefinitionCount];
        dogDef[(int)ObjdField.Type] = XPerson.PersonType;
        var dog = new XPerson(19, dogDef, 4)
        {
            Name = "user00035",
            TypeRecord = new TypeRecord(0x10000035) { ObjectType = 2, CatalogName = "Luna", Name = "User00035 - Dog" },
        };
        dog[PersonData.Gender] = 2;

        var puddleDef = new short[XObject.DefinitionCount];
        puddleDef[(int)ObjdField.Type] = 4;
        var puddle = new XObject(42, puddleDef, 6)
        {
            Name = "Flood - master",
            TypeRecord = new TypeRecord(0x12340042) { ObjectType = 4, CatalogName = "Puddle", Name = "Flood - master" },
        };
        puddle.Attributes[3] = dog.Id;
        puddle.Data[3] = 0;

        world.Add(actor);
        world.Add(dog);
        world.Add(puddle);

        var menuContext = new InteractionMenuContext(world)
        {
            Current = new ActionQueueSlot
            {
                Person = actor,
                Owner = puddle,
                Secondary = puddle,
                RawDword10 = 1,
            },
        };
        var frame = new StackFrame(puddle.Id, null!, null!);
        menuContext.Add("Scold $NameAttrib:3", puddle.Id, frame);
        Assert.Equal("Scold Luna", Assert.Single(menuContext.Choices).ActionText);

        var expandedDialog = menuContext.Expand("$me scolded $NameAttrib:3 ($Attrib:3) near $object", actor, frame);
        Assert.Equal("Claire scolded Luna (19) near Flood - master", expandedDialog);

        var gameDir = LocateGameDirectory();
        var house05 = gameDir is null ? null : Path.Combine(gameDir, "UserData", "Houses", "House05.iff");
        if (gameDir is not null && File.Exists(house05) && File.Exists(Path.Combine(gameDir, "ExpansionPack5", "ExpansionPack5.far")))
        {
            var boot = WorldBootstrap.Load(gameDir, house05!);
            var bella = boot.World.WalkOrder.OfType<XPerson>().First(p => p[PersonData.Gender] < 2 && p[PersonData.PersonAge] >= 18);
            var floodMaster = boot.Registry.Entries.FirstOrDefault(e =>
                string.Equals(e.Chunk.Label, "Flood - master", StringComparison.OrdinalIgnoreCase));
            var dogTemplate = boot.Registry.Find(0x4A70DF92u);
            if (floodMaster is not null && dogTemplate is not null && boot.World.ObjectFactory is not null)
            {
                var liveDog = Assert.IsType<XPerson>(boot.World.ObjectFactory(unchecked((int)dogTemplate.Guid))!);
                liveDog.Name = "user00035";
                liveDog.TypeRecord = new TypeRecord(liveDog.TypeRecord!.Key)
                {
                    ObjectType = 2,
                    CatalogName = "Luna",
                    Name = "User00035 - Dog",
                    BehaviorScope = liveDog.TypeRecord.BehaviorScope,
                    Interactions = liveDog.TypeRecord.Interactions,
                };
                liveDog[PersonData.Gender] = 2;
                liveDog[PersonData.PersonAge] = 27;
                liveDog.PersonData[0x41] = 2;
                liveDog.Position = new ObjectPosition(24 * 16 + 8, 25 * 16 + 8, 1);
                boot.World.Add(liveDog);

                var roomMap = boot.World.LotRoomMaps[1];
                var (indoorX, indoorY) = Enumerable.Range(8, 48)
                    .SelectMany(x => Enumerable.Range(8, 48).Select(y => (x, y)))
                    .First(t => !roomMap.IsOutside(roomMap.RoomAt(t.x, t.y)));
                var indoorRoom = checked((short)roomMap.RoomAt(indoorX, indoorY));

                var floodGroup = boot.World.ObjectGroupFactory?.Invoke(unchecked((int)floodMaster.Guid));
                var livePuddle = floodGroup?.FirstOrDefault(o => o.MultiTileMasterId == 0)
                    ?? boot.World.ObjectFactory(unchecked((int)floodMaster.Guid))!;
                if (floodGroup is null)
                {
                    livePuddle.Position = new ObjectPosition(indoorX * 16 + 8, indoorY * 16 + 8, 1);
                    livePuddle[ObjectData.Room] = indoorRoom;
                    boot.World.Add(livePuddle);
                }
                else
                {
                    foreach (var part in floodGroup)
                    {
                        part.Position = new ObjectPosition(indoorX * 16 + 8, indoorY * 16 + 8, 1);
                        part[ObjectData.Room] = indoorRoom;
                        boot.World.Add(part);
                    }
                }
                livePuddle.Attributes[3] = liveDog.StackObjectKey;

                var choices = InteractionMenus.Read(boot.World, bella, livePuddle);
                Assert.Contains(choices, c => string.Equals(c.ActionText, "Scold Luna", StringComparison.Ordinal));
                Assert.DoesNotContain(choices, c => c.ActionText?.Contains("$NameAttrib", StringComparison.OrdinalIgnoreCase) == true);
            }
        }
    }

    [Fact]
    public void StreamingFarArchiveAndLazyDownloadsIff_DoNotEagerlyPinLargePayloads()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sims-lazy-mem-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            byte[] entryA = Encoding.ASCII.GetBytes("alpha-payload");
            byte[] entryB = new byte[64 * 1024];
            for (int i = 0; i < entryB.Length; i++) entryB[i] = (byte)((i * 31 + 7) & 0xFF);

            string farPath = Path.Combine(tempRoot, "test.far");
            using (var ms = new MemoryStream())
            {
                ms.Write("FAR!byAZ"u8);
                Span<byte> u32 = stackalloc byte[4];
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(u32, 1u);
                ms.Write(u32);
                uint manifestOffset = (uint)(16 + entryA.Length + entryB.Length);
                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(u32, manifestOffset);
                ms.Write(u32);
                ms.Write(entryA);
                ms.Write(entryB);

                System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(u32, 2u);
                ms.Write(u32);
                void WriteFarEntry(string name, int offset, int length)
                {
                    Span<byte> hdr = stackalloc byte[16];
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(hdr[0..4], (uint)length);
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(hdr[4..8], (uint)length);
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(hdr[8..12], (uint)offset);
                    byte[] nameBytes = Encoding.ASCII.GetBytes(name);
                    System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(hdr[12..16], (uint)nameBytes.Length);
                    ms.Write(hdr);
                    ms.Write(nameBytes);
                }
                WriteFarEntry(@"Sub\Alpha.dat", 16, entryA.Length);
                WriteFarEntry(@"Sub\Beta.bin", 16 + entryA.Length, entryB.Length);
                File.WriteAllBytes(farPath, ms.ToArray());
            }

            var diskFar = new FARArchive(farPath);
            var memFar = new FARArchive(File.ReadAllBytes(farPath));
            Assert.Equal(memFar.Entries.Count, diskFar.Entries.Count);
            Assert.Equal(entryA, diskFar.Read("Sub/Alpha.dat"));
            Assert.Equal(entryB, diskFar.Read("Sub/Beta.bin"));
            Assert.Throws<ContentError>(() => diskFar.Read("Sub/Missing.bin"));

            var downloadsDir = Path.Combine(tempRoot, "Downloads");
            Directory.CreateDirectory(downloadsDir);
            var objdBytes = new byte[0xDC];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(objdBytes.AsSpan(0, 4), 138);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(objdBytes.AsSpan(0x1C, 4), 0xCAFE1234u);
            var largeSpr2 = new byte[128 * 1024];
            for (int i = 0; i < largeSpr2.Length; i++) largeSpr2[i] = (byte)((i * 17 + 3) & 0xFF);
            var ccIffBytes = BuildSingleOrMultiChunkIff(("OBJD", 128, objdBytes), ("SPR2", 200, largeSpr2));
            var ccIffPath = Path.Combine(downloadsDir, "CustomSofa.iff");
            File.WriteAllBytes(ccIffPath, ccIffBytes);

            var registry = ObjectRegistry.Scan(tempRoot);
            var scannedEntry = registry.Find(0xCAFE1234u);
            Assert.NotNull(scannedEntry);

            var bytesField = typeof(IffFile).GetField("_bytes", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.NotNull(bytesField);
            var backingBeforeRead = (ReadOnlyMemory<byte>)bytesField!.GetValue(scannedEntry!.File)!;
            Assert.True(backingBeforeRead.IsEmpty);

            var spr2Chunk = scannedEntry.File.Find(ResourceType.Spr2, 200);
            Assert.NotNull(spr2Chunk);
            Assert.Equal(largeSpr2, spr2Chunk!.Data.ToArray());
            Assert.Equal(ccIffBytes, scannedEntry.File.Bytes.ToArray());

            Assert.Contains("workingSetMiB=", SimsSDL.Client.AppLog.FormatMemorySummary(), StringComparison.Ordinal);
        }
        finally
        {
            DeleteTempTree(tempRoot);
        }
    }
}
