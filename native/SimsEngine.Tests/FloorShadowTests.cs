using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using SimsSimulation;

namespace SimsEngine.Tests;

[Collection("Neighborhoods")]
public sealed class FloorShadowTests
{
    [Fact]
    public void RotateShadowId_RotatesCardinalAndDiagonalNibblesIndependently_And_Preserves16()
    {
        for (var turns = 0; turns < 4; turns++)
        {
            Assert.Equal(0, SceneExporter.RotateShadowId(0, turns));
            Assert.Equal(16, SceneExporter.RotateShadowId(16, turns));
        }

        Assert.Equal(8, SceneExporter.RotateShadowId(1, 1));
        Assert.Equal(4, SceneExporter.RotateShadowId(1, 2));
        Assert.Equal(2, SceneExporter.RotateShadowId(1, 3));
        Assert.Equal(1, SceneExporter.RotateShadowId(1, 4));

        Assert.Equal(64, SceneExporter.RotateShadowId(128, 1));
        Assert.Equal(32, SceneExporter.RotateShadowId(128, 2));
        Assert.Equal(16, SceneExporter.RotateShadowId(128, 3));
        Assert.Equal(128, SceneExporter.RotateShadowId(128, 4));

        var validCount = 0;
        for (var mask = 0; mask < 256; mask++)
        {
            if (!SceneExporter.ShadowMaskIsValid(mask)) continue;
            validCount++;
            if (mask == 16) continue;
            for (var turns = 1; turns < 4; turns++)
                Assert.True(SceneExporter.ShadowMaskIsValid(SceneExporter.RotateShadowId(mask, turns)));
            Assert.Equal(mask, SceneExporter.RotateShadowId(mask, 4));
        }
        Assert.Equal(47, validCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MultiTile2x3Table_HasSeamlessEdgeContinuityAcrossAllQuarterTurns(int turns)
    {
        var rawGrid = new Dictionary<(int X, int Y), int>
        {
            [(0, 0)] = 76,
            [(0, 1)] = 205,
            [(0, 2)] = 137,
            [(1, 0)] = 38,
            [(1, 1)] = 55,
            [(1, 2)] = 19,
        };

        static (int X, int Y) RotateOffset(int x, int y, int quarterTurns)
        {
            for (var step = 0; step < quarterTurns; step++)
                (x, y) = (-y, x);
            return (x, y);
        }

        var rotatedGrid = rawGrid.ToDictionary(
            pair => RotateOffset(pair.Key.X, pair.Key.Y, turns),
            pair => SceneExporter.RotateShadowId(pair.Value, turns));

        foreach (var ((cx, cy), mask) in rotatedGrid)
        {
            var lookups = SceneExporter.ShadowLookupValues(mask);
            Assert.DoesNotContain(lookups, value => value is 2 or 4 or 6);

            for (var step = 0; step <= 8; step++)
            {
                var t = step / 8f;

                var topShade = SceneExporter.EvaluateFloorShadowShade(lookups, t, 0f);
                if (rotatedGrid.TryGetValue((cx, cy - 1), out var northMask))
                {
                    var northShade = SceneExporter.EvaluateFloorShadowShade(
                        SceneExporter.ShadowLookupValues(northMask), t, 1f);
                    Assert.Equal(northShade, topShade, 5);
                }
                else Assert.Equal(0f, topShade, 5);

                var leftShade = SceneExporter.EvaluateFloorShadowShade(lookups, 0f, t);
                if (rotatedGrid.TryGetValue((cx - 1, cy), out var westMask))
                {
                    var westShade = SceneExporter.EvaluateFloorShadowShade(
                        SceneExporter.ShadowLookupValues(westMask), 1f, t);
                    Assert.Equal(westShade, leftShade, 5);
                }
                else Assert.Equal(0f, leftShade, 5);

                if (!rotatedGrid.ContainsKey((cx, cy + 1)))
                    Assert.Equal(0f, SceneExporter.EvaluateFloorShadowShade(lookups, t, 1f), 5);

                if (!rotatedGrid.ContainsKey((cx + 1, cy)))
                    Assert.Equal(0f, SceneExporter.EvaluateFloorShadowShade(lookups, 1f, t), 5);
            }
        }
    }

    [Fact]
    public void Export_MultiTile2x3TableWithPositiveShadowBrightness_EmitsConnectedRotatedMasksAndAttenuatesAlpha()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sims-floor-shadow-{Guid.NewGuid():N}");
        var gameRoot = Path.Combine(tempRoot, "game");
        var objectsDir = Path.Combine(gameRoot, "GameData", "Objects");
        var sceneDir0 = Path.Combine(tempRoot, "scene-rot0");
        var sceneDir1 = Path.Combine(tempRoot, "scene-rot1");
        Directory.CreateDirectory(objectsDir);
        Directory.CreateDirectory(sceneDir0);
        Directory.CreateDirectory(sceneDir1);

        try
        {
            File.WriteAllBytes(Path.Combine(gameRoot, "GameData", "floors.iff"), BuildSyntheticFloorsIff());
            File.WriteAllBytes(Path.Combine(objectsDir, "DiningTable2x3.iff"), BuildSynthetic2x3TableIff(shadowBrightness: 100));

            var registry = ObjectRegistry.Scan(gameRoot);
            var lot = BuildEmptyFlatLot();
            var world = new SimulationWorld { ObjectRegistry = registry };
            world.Clock.Restore(12, 0, 0);
            var roomMap = RoomMap.Build(lot, 1, 64, 64);
            world.LotRoomMaps[1] = roomMap;
            foreach (var roomId in roomMap.RoomIds)
                world.PersonRoomMotiveEntries[roomId] = new PersonRoomMotiveEntry(100f, IsOutside: roomMap.IsOutside(roomId));

            for (var ox = 0; ox < 2; ox++)
            for (var oy = 0; oy < 3; oy++)
            {
                var guid = 0x70000100u + (uint)(ox * 3 + oy + 1);
                var entry = registry.Find(guid)!;
                Assert.NotNull(entry);
                var id = (short)(ox * 3 + oy + 1);
                var part = new XObject(id, entry.Definition.Fields.Select(v => (short)v).ToArray())
                {
                    TypeRecord = new TypeRecord(unchecked((int)guid)),
                    Position = new ObjectPosition((10 + ox) * 16 + 8, (10 + oy) * 16 + 8, 1),
                };
                part[ObjectData.Direction] = 0;
                world.Add(part);
            }

            var path0 = SceneExporter.Export(
                lot, world, registry, gameRoot, sceneDir0,
                house: 5, revision: 1, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            var path1 = SceneExporter.Export(
                lot, world, registry, gameRoot, sceneDir1,
                house: 5, revision: 2, viewLevel: 1, wallMode: "down", cameraOrientation: 1);

            var shadows0 = ReadExportedSpriteShadows(path0);
            var shadows1 = ReadExportedSpriteShadows(path1);
            Assert.Equal(6, shadows0.Count);
            Assert.Equal(6, shadows1.Count);

            Assert.Equal([19, 38, 55, 76, 137, 205], shadows0.Select(s => s.Shadow).Order().ToArray());
            var expectedRot1 = new[] { 19, 38, 55, 76, 137, 205 }
                .Select(id => SceneExporter.RotateShadowId(id, 1))
                .Order()
                .ToArray();
            Assert.Equal(expectedRot1, shadows1.Select(s => s.Shadow).Order().ToArray());

            foreach (var item in shadows0)
            {
                Assert.Equal($"floor-shadow-{item.Shadow}-100-2.rgba", item.TextureFile);
                var rgba = File.ReadAllBytes(Path.Combine(sceneDir0, item.TextureFile));
                var maxAlpha = 0;
                for (var i = 3; i < rgba.Length; i += 4)
                    if (rgba[i] > maxAlpha) maxAlpha = rgba[i];
                Assert.InRange(maxAlpha, 80, 155);
            }
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static List<(int Shadow, string TextureFile)> ReadExportedSpriteShadows(string jsonPath)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
        var textures = doc.RootElement.GetProperty("textures")
            .EnumerateArray()
            .Select(t => t.GetProperty("file").GetString()!)
            .ToArray();
        var result = new List<(int Shadow, string TextureFile)>();
        foreach (var sprite in doc.RootElement.GetProperty("sprites").EnumerateArray())
        {
            var shadow = sprite.GetProperty("shadow").GetInt32();
            var floorShadow = sprite.GetProperty("floorShadow");
            Assert.NotEqual(JsonValueKind.Null, floorShadow.ValueKind);
            var texIdx = floorShadow.GetProperty("texture").GetInt32();
            result.Add((shadow, textures[texIdx]));
        }
        return result;
    }

    private static byte[] BuildSyntheticFloorsIff()
    {
        static byte[] BuildDiamondSpr2(int width, int height, byte fillIndex)
        {
            var frame = new ChunkBuilder()
                .U16((ushort)width)
                .U16((ushort)height)
                .U32(3)
                .U16(0)
                .U16(2)
                .S16(0)
                .S16(0);
            var halfH = height / 2f;
            var centerX = width / 2f;
            for (var row = 0; row < height; row++)
            {
                var dy = MathF.Abs(row + 0.5f - halfH) / halfH;
                var spanHalf = Math.Max(1, (int)MathF.Round((1f - dy) * centerX));
                var startCol = Math.Clamp((int)centerX - spanHalf, 0, width - 1);
                var count = Math.Clamp(spanHalf * 2, 1, width - startCol);
                frame.U16(0x0000);
                if (startCol > 0) frame.U16((ushort)(0x6000 | startCol));
                frame.U16((ushort)(0xC000 | count));
                for (var c = 0; c < count; c++) frame.U8(fillIndex);
                if ((count & 1) != 0) frame.U8(0);
            }
            frame.U16(0xA000);
            var frameBytes = frame.ToArray();
            return new ChunkBuilder()
                .U32(1000)
                .U32(1)
                .S32(-1)
                .S32(16)
                .Raw(frameBytes)
                .ToArray();
        }

        return ChunkBuilder.File(
            ("SPR2", 0x000, BuildDiamondSpr2(31, 16, 0)),
            ("SPR2", 0x100, BuildDiamondSpr2(63, 32, 0)),
            ("SPR2", 0x200, BuildDiamondSpr2(127, 64, 0)),
            ("SPR2", 0x300, BuildDiamondSpr2(31, 16, 64)),
            ("SPR2", 0x310, BuildDiamondSpr2(31, 16, 64)),
            ("SPR2", 0x320, BuildDiamondSpr2(63, 32, 64)),
            ("SPR2", 0x330, BuildDiamondSpr2(63, 32, 64)),
            ("SPR2", 0x340, BuildDiamondSpr2(127, 64, 64)),
            ("SPR2", 0x350, BuildDiamondSpr2(127, 64, 64)));
    }

    private static byte[] BuildSynthetic2x3TableIff(short shadowBrightness)
    {
        static byte[] BuildObjd(uint guid, ushort masterId, ushort subIndex, short shadow, short brightness, ushort baseGraphic)
        {
            var fields = new ushort[XObject.DefinitionCount];
            fields[(int)ObjdField.Version1] = 138;
            fields[(int)ObjdField.BaseGraphic] = baseGraphic;
            fields[(int)ObjdField.NumGraphics] = 1;
            fields[(int)ObjdField.Type] = 4;
            fields[(int)ObjdField.MasterId] = masterId;
            fields[(int)ObjdField.SubIndex] = subIndex;
            fields[(int)ObjdField.Guid1] = (ushort)(guid & 0xFFFF);
            fields[(int)ObjdField.Guid2] = (ushort)(guid >> 16);
            fields[(int)ObjdField.Shadow] = unchecked((ushort)shadow);
            fields[(int)ObjdField.ShadowBrightness] = unchecked((ushort)brightness);
            var builder = new ChunkBuilder();
            foreach (var field in fields) builder.U16(field);
            return builder.ToArray();
        }

        var palt = new ChunkBuilder().U32(1).U32(256).Raw(new byte[8]).Raw(new byte[256 * 3]).ToArray();
        var sprFrame = new ChunkBuilder()
            .U16(4).U16(4).U32(7).U16(1).U16(0).S16(0).S16(0)
            .U16(0x0000).U16(0x4000 | 1).U8(128).U8(1).U8(31).U8(0)
            .U16(0xA000)
            .ToArray();
        var spr2 = new ChunkBuilder().U32(1000).U32(1).S32(1).S32(16).Raw(sprFrame).ToArray();
        var dgrp = new ChunkBuilder().S16(20004).U32(12);
        foreach (var dirFlag in new uint[] { 1, 4, 16, 64 })
        foreach (var zoom in new uint[] { 1, 2, 3 })
        {
            dgrp.U32(dirFlag).U32(zoom).U32(1)
                .U32(100).U32(0).S32(0).S32(0).S32(0).U32(0).S32(0).S32(0);
        }

        var chunks = new List<(string Type, ushort Id, byte[] Data)>
        {
            ("PALT", 1, palt),
            ("SPR2", 100, spr2),
            ("DGRP", 200, dgrp.ToArray()),
            ("OBJD", 16800, BuildObjd(0x70000100u, masterId: 10, subIndex: 0xFFFF, shadow: 0, brightness: 0, baseGraphic: 0)),
        };
        ushort nextChunkId = 16801;
        for (var ox = 0; ox < 2; ox++)
        for (var oy = 0; oy < 3; oy++)
        {
            var subIndex = (ushort)(((byte)ox << 8) | (byte)oy);
            var guid = 0x70000100u + (uint)(ox * 3 + oy + 1);
            chunks.Add(("OBJD", nextChunkId++, BuildObjd(guid, masterId: 10, subIndex: subIndex, shadow: 0, brightness: shadowBrightness, baseGraphic: 200)));
        }
        return ChunkBuilder.File(chunks.ToArray());
    }

    private static IffFile BuildEmptyFlatLot(byte[]? wallData = null)
    {
        var header = new byte[IffFile.HeaderSize];
        Encoding.ASCII.GetBytes("IFF FILE 2.5:TYPE FOLLOWED BY SIZE\0 JAMIE DOORNBOS & MAXIS 1").CopyTo(header, 0);
        var iff = new IffFile(header, "flat-lot.iff");
        var objtStream = PersistWriter.Start(false, 3, "tjbo");
        objtStream.Int32(0);
        iff = iff.WithAddedChunk(ResourceType.Parse("objt"), 0, objtStream.ToArray());
        iff = iff.WithAddedChunk(ResourceType.Parse("Arry"), 0, BuildLotArrayChunk(64, 64, 2, new byte[64 * 64 * 2]));
        var outdoorFlags = Enumerable.Repeat((byte)0x14, 64 * 64).ToArray();
        iff = iff.WithAddedChunk(ResourceType.Parse("Arry"), 8, BuildLotArrayChunk(64, 64, 1, outdoorFlags));
        iff = iff.WithAddedChunk(ResourceType.Parse("Arry"), 2, BuildLotArrayChunk(64, 64, 8, wallData ?? new byte[64 * 64 * 8]));
        return iff;
    }

    private static byte[] BuildLotArrayChunk(int rows, int width, int elementSize, ReadOnlySpan<byte> data)
    {
        var chunk = new byte[20 + data.Length];
        BinaryPrimitives.WriteInt16LittleEndian(chunk.AsSpan(0, 2), 0);
        BinaryPrimitives.WriteInt16LittleEndian(chunk.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(4, 4), rows);
        BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(8, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(12, 4), elementSize);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.AsSpan(16, 4), 0u);
        data.CopyTo(chunk.AsSpan(20));
        return chunk;
    }

    private static byte[] BuildSpr1Chunk(int frameCount)
    {
        var headerSize = 12 + frameCount * 4;
        var builder = new ChunkBuilder().U32(504).U32((uint)frameCount).U32(1);
        for (var i = 0; i < frameCount; i++) builder.U32((uint)headerSize);
        return builder
            .U16(0).U16(0).U16(2).U16(2)
            .U8(4).U8(0).U8(2).U8(2).U8(1).U8(1).U8(5).U8(0)
            .ToArray();
    }

    [Fact]
    public void Export_WallJunctionUsesTileRoom_AndRuntimeSlotSpritesHideAtFarZoom()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sims-wave3-scene-{Guid.NewGuid():N}");
        var gameRoot = Path.Combine(tempRoot, "game");
        var objectsDir = Path.Combine(gameRoot, "GameData", "Objects");
        var sceneDir = Path.Combine(tempRoot, "scene");
        Directory.CreateDirectory(objectsDir);
        Directory.CreateDirectory(sceneDir);

        try
        {
            var palt = new ChunkBuilder().U32(1).U32(2).U32(0).U32(0).Raw([10, 20, 30, 240, 240, 240]).ToArray();
            var wallsIff = ChunkBuilder.File(
                ("PALT", 1, palt),
                ("SPR#", 4096, BuildSpr1Chunk(16)),
                ("SPR#", 4097, BuildSpr1Chunk(16)),
                ("SPR#", 4098, BuildSpr1Chunk(16)));
            File.WriteAllBytes(Path.Combine(gameRoot, "GameData", "walls.iff"), wallsIff);
            File.WriteAllBytes(Path.Combine(gameRoot, "GameData", "floors.iff"), BuildSyntheticFloorsIff());
            File.WriteAllBytes(Path.Combine(objectsDir, "DiningTable2x3.iff"), BuildSynthetic2x3TableIff(shadowBrightness: 100));

            var registry = ObjectRegistry.Scan(gameRoot);
            var wallData = new byte[64 * 64 * 8];
            for (var x = 10; x <= 14; x++)
            {
                wallData[(10 * 64 + x) * 8] |= 0x01;
                wallData[(15 * 64 + x) * 8] |= 0x01;
            }
            for (var y = 10; y <= 14; y++)
            {
                wallData[(y * 64 + 10) * 8] |= 0x02;
                wallData[(y * 64 + 15) * 8] |= 0x02;
            }
            wallData[(12 * 64 + 12) * 8] |= 0x01;

            var lot = BuildEmptyFlatLot(wallData);
            var spritesBytes = ChunkBuilder.File(("PALT", 1, palt), ("SPR#", 104, BuildSpr1Chunk(3)));
            var spritesIff = new IffFile(spritesBytes, "Sprites.iff");
            var world = new SimulationWorld { ObjectRegistry = registry, GlobalSprites = spritesIff };
            world.Clock.Restore(12, 0, 0);
            var roomMap = RoomMap.Build(lot, 1, 64, 64);
            world.LotRoomMaps[1] = roomMap;
            foreach (var roomId in roomMap.RoomIds)
                world.PersonRoomMotiveEntries[roomId] = new PersonRoomMotiveEntry(100f, IsOutside: roomMap.IsOutside(roomId));

            var guid = 0x70000101u;
            var entry = registry.Find(guid)!;
            var obj = new XObject(1, entry.Definition.Fields.Select(v => (short)v).ToArray())
            {
                TypeRecord = new TypeRecord(unchecked((int)guid)),
                Position = new ObjectPosition(12 * 16 + 8, 12 * 16 + 8, 1),
            };
            var runtimeSlot = new ObjectRuntimeSlot();
            runtimeSlot.WriteWord(0x10, 1);
            runtimeSlot.WriteWord(0x14, 104);
            obj.RuntimeSlots.Add(runtimeSlot);
            world.Add(obj);

            var scenePath = SceneExporter.Export(
                lot, world, registry, gameRoot, sceneDir,
                house: 5, revision: 1, viewLevel: 1, wallMode: "up", cameraOrientation: 0);

            using var doc = JsonDocument.Parse(File.ReadAllText(scenePath));
            var sprites = doc.RootElement.GetProperty("sprites").EnumerateArray().ToArray();

            var junction = sprites.First(s =>
                s.TryGetProperty("junction", out var j) &&
                j.GetProperty("x").GetInt32() == 12 &&
                j.GetProperty("y").GetInt32() == 12);
            Assert.Equal((int)roomMap.RoomAt(12, 12), junction.GetProperty("room").GetInt32());

            var slotSprite = sprites.First(s =>
                s.TryGetProperty("objectID", out var idEl) && idEl.GetInt32() == 1 &&
                (!s.TryGetProperty("shadow", out var sh) || sh.ValueKind == JsonValueKind.Null));
            Assert.True(slotSprite.GetProperty("hideAtFarZoom").GetBoolean());
            Assert.True(!slotSprite.TryGetProperty("far", out var farEl) || farEl.ValueKind == JsonValueKind.Null);
            Assert.True(slotSprite.TryGetProperty("near", out var nearEl) && nearEl.ValueKind == JsonValueKind.Object);
            Assert.True(nearEl.GetProperty("width").GetSingle() > 0f);
            Assert.True(!slotSprite.TryGetProperty("depthTexture", out var dtNone) || dtNone.ValueKind == JsonValueKind.Null);
            Assert.True(!slotSprite.TryGetProperty("room", out var roomNone) || roomNone.ValueKind == JsonValueKind.Null);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Export_FliesRuntimeSlotSprite_UsesRoomLightingTranslucentWingsAndDepthBuffer()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"sims-flies-scene-{Guid.NewGuid():N}");
        var gameRoot = Path.Combine(tempRoot, "game");
        var objectsDir = Path.Combine(gameRoot, "GameData", "Objects");
        var sceneDir = Path.Combine(tempRoot, "scene");
        Directory.CreateDirectory(objectsDir);
        Directory.CreateDirectory(sceneDir);

        try
        {
            var palt = new ChunkBuilder()
                .U32(1).U32(3).U32(0).U32(0)
                .Raw([6, 255, 0, 115, 115, 115, 0, 0, 0])
                .ToArray();
            var fliesFrame = new ChunkBuilder()
                .U16(0).U16(0).U16(2).U16(3)
                .U8(4).U8(0).U8(3).U8(3).U8(1).U8(2).U8(1).U8(0)
                .U8(5).U8(0)
                .ToArray();
            var headerSize = 12 + 3 * 4;
            var fliesSpr = new ChunkBuilder()
                .U32(504).U32(3).U32(9)
                .U32((uint)headerSize).U32((uint)headerSize).U32((uint)headerSize)
                .Raw(fliesFrame)
                .ToArray();

            var wallsIff = ChunkBuilder.File(
                ("PALT", 1, palt),
                ("SPR#", 4096, BuildSpr1Chunk(16)),
                ("SPR#", 4097, BuildSpr1Chunk(16)),
                ("SPR#", 4098, BuildSpr1Chunk(16)));
            File.WriteAllBytes(Path.Combine(gameRoot, "GameData", "walls.iff"), wallsIff);
            File.WriteAllBytes(Path.Combine(gameRoot, "GameData", "floors.iff"), BuildSyntheticFloorsIff());
            File.WriteAllBytes(Path.Combine(objectsDir, "DiningTable2x3.iff"), BuildSynthetic2x3TableIff(shadowBrightness: 100));

            var registry = ObjectRegistry.Scan(gameRoot);
            var wallData = new byte[64 * 64 * 8];
            for (var x = 10; x <= 14; x++)
            {
                wallData[(10 * 64 + x) * 8] |= 0x01;
                wallData[(15 * 64 + x) * 8] |= 0x01;
            }
            for (var y = 10; y <= 14; y++)
            {
                wallData[(y * 64 + 10) * 8] |= 0x02;
                wallData[(y * 64 + 15) * 8] |= 0x02;
            }

            var lot = BuildEmptyFlatLot(wallData);
            var spritesIff = new IffFile(ChunkBuilder.File(("PALT", 9, palt), ("SPR#", 508, fliesSpr)), "Sprites.iff");
            var world = new SimulationWorld { ObjectRegistry = registry, GlobalSprites = spritesIff };
            world.Clock.Restore(22, 0, 0);
            var roomMap = RoomMap.Build(lot, 1, 64, 64);
            world.LotRoomMaps[1] = roomMap;
            foreach (var roomId in roomMap.RoomIds)
                world.PersonRoomMotiveEntries[roomId] = new PersonRoomMotiveEntry(100f, IsOutside: roomMap.IsOutside(roomId));

            var guid = 0x70000101u;
            var entry = registry.Find(guid)!;
            var obj = new XObject(1, entry.Definition.Fields.Select(v => (short)v).ToArray())
            {
                TypeRecord = new TypeRecord(unchecked((int)guid)),
                Position = new ObjectPosition(14 * 16 + 8, 14 * 16 + 8, 1),
            };
            var runtimeSlot = new ObjectRuntimeSlot();
            runtimeSlot.WriteWord(0x08, BitConverter.SingleToInt32Bits(5.0f));
            runtimeSlot.WriteWord(0x10, -1);
            runtimeSlot.WriteWord(0x14, 508);
            obj.RuntimeSlots.Add(runtimeSlot);
            world.Add(obj);

            var scenePath = SceneExporter.Export(
                lot, world, registry, gameRoot, sceneDir,
                house: 5, revision: 1, viewLevel: 1, wallMode: "up", cameraOrientation: 0);

            using var doc = JsonDocument.Parse(File.ReadAllText(scenePath));
            var textures = doc.RootElement.GetProperty("textures").EnumerateArray().ToArray();
            var sprites = doc.RootElement.GetProperty("sprites").EnumerateArray().ToArray();

            var fliesSprite = sprites.First(s =>
                s.TryGetProperty("objectID", out var idEl) && idEl.GetInt32() == 1 &&
                s.TryGetProperty("hideAtFarZoom", out var hideEl) && hideEl.GetBoolean());

            Assert.Equal((int)roomMap.RoomAt(14, 14), fliesSprite.GetProperty("room").GetInt32());
            Assert.True(fliesSprite.TryGetProperty("depthTexture", out var dtEl) && dtEl.ValueKind == JsonValueKind.Number);
            Assert.True(fliesSprite.TryGetProperty("depthNear", out var nearZ) && nearZ.GetSingle() > 0f);
            Assert.True(fliesSprite.TryGetProperty("depthFar", out var farZ) && farZ.GetSingle() > nearZ.GetSingle());
            var nearObj = fliesSprite.GetProperty("near");
            Assert.True(nearObj.TryGetProperty("depthTexture", out var nearDtEl) && nearDtEl.ValueKind == JsonValueKind.Number);

            var colorFile = textures[fliesSprite.GetProperty("texture").GetInt32()].GetProperty("file").GetString()!;
            var rgba = File.ReadAllBytes(Path.Combine(sceneDir, colorFile));
            Assert.Equal(120, rgba[3]);
            Assert.Equal(255, rgba[7]);
            Assert.Equal(120, rgba[11]);

            var depthFile = textures[dtEl.GetInt32()].GetProperty("file").GetString()!;
            var depthBytes = File.ReadAllBytes(Path.Combine(sceneDir, depthFile));
            Assert.All(depthBytes.Take(3), b => Assert.InRange(b, (byte)1, (byte)254));
            Assert.All(depthBytes.Skip(3), b => Assert.Equal((byte)255, b));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
        }
    }

    [InstalledFact]
    public void Export_StandingSimAvatars_UseSoftEllipticalShadow0NotDiamondShadow16()
    {
        var gameDir = TestGameLocator.Locate();
        var house05 = gameDir is null ? null : Path.Combine(gameDir, "UserData", "Houses", "House05.iff");
        Assert.NotNull(gameDir);
        TestGameLocator.RequireFile(house05);

        var tempDir = Path.Combine(Path.GetTempPath(), $"sims-avatar-shadow-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var boot = WorldBootstrap.Load(gameDir, house05!);
            var peopleById = boot.World.WalkOrder.OfType<XPerson>().ToDictionary(p => p.Id);

            void AssertScene(string scenePath)
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(scenePath));
                var textures = doc.RootElement.GetProperty("textures")
                    .EnumerateArray()
                    .Select(t => t.GetProperty("file").GetString()!)
                    .ToArray();
                var shadowedMeshes = doc.RootElement.GetProperty("meshes")
                    .EnumerateArray()
                    .Where(m => m.TryGetProperty("floorShadow", out var fs) && fs.ValueKind == JsonValueKind.Object)
                    .ToArray();

                Assert.NotEmpty(shadowedMeshes);
                var sawAdult = false;
                foreach (var mesh in shadowedMeshes)
                {
                    var med = mesh.GetProperty("floorShadow");
                    var near = mesh.GetProperty("floorShadowNear");
                    var far = mesh.GetProperty("floorShadowFar");
                    Assert.Equal(JsonValueKind.Object, near.ValueKind);
                    Assert.Equal(JsonValueKind.Object, far.ValueKind);

                    foreach (var zoomObj in new[] { med, near, far })
                    {
                        var file = textures[zoomObj.GetProperty("texture").GetInt32()];
                        Assert.StartsWith("floor-shadow-0-", file, StringComparison.Ordinal);
                        Assert.DoesNotContain("floor-shadow-16-", file, StringComparison.Ordinal);
                    }

                    var objectId = mesh.GetProperty("objectID").GetInt16();
                    var person = peopleById[objectId];
                    var isScaledSmaller = person[PersonData.Gender] >= 2 || PersonAgeCategory.IsChild(person[PersonData.PersonAge]);
                    var expectedScale = isScaledSmaller ? 0.78f : 1f;
                    var width = med.GetProperty("width").GetSingle();
                    var height = med.GetProperty("height").GetSingle();
                    Assert.InRange(width, 63f * expectedScale - 0.1f, 63f * expectedScale + 0.1f);
                    Assert.InRange(height, 32f * expectedScale - 0.1f, 32f * expectedScale + 0.1f);
                    if (!isScaledSmaller)
                        sawAdult = true;
                }
                Assert.True(sawAdult);
            }

            var dawnScenePath = SceneExporter.Export(boot.Lot, boot.World, boot.Registry, gameDir, tempDir, 5, 1, wallMode: "up");
            AssertScene(dawnScenePath);

            boot.World.Clock.Restore(12, 0, 0);
            var noonScenePath = SceneExporter.Export(boot.Lot, boot.World, boot.Registry, gameDir, tempDir, 5, 2, wallMode: "up");
            AssertScene(noonScenePath);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [InstalledFact]
    public void Export_And_Animation_VehiclesUseDynamicShadowAndNeverLeaveStaleVoxelHull()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir(5);

        var sessionDir = Path.Combine(Path.GetTempPath(), $"sims-voxel-vehicle-{Guid.NewGuid():N}");
        InMemorySessionAssets.EnableRoot(sessionDir);
        try
        {
            using var profile = SimsEngine.Tests.E2E.E2EHarness.CreateIsolatedProfile(gameDir, 5);
            using var server = SimsEngine.Tests.E2E.E2EHarness.StartServer(profile, house: 5);
            var world = server.World!;
            var lot = new IffFile(File.ReadAllBytes(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")), "House05.iff");
            var registry = world.ObjectRegistry!;
            world.Clock.Restore(7, 58, 0);

            var animState = new SceneExporter.AnimationState();
            long updates = 0;

            void StepTick()
            {
                while (world.HasVisibleBlockingDialog)
                {
                    var blocking = world.DialogRecords.FirstOrDefault(d => d.Visible && d.Blocking && d.State < 2);
                    if (blocking is null) break;
                    server.HandleJson("dialogResponse", new { token = blocking.Token, code = (byte)0 });
                }
                server.BatchRun(1);
                updates++;
            }

            bool HasSchoolBus() => world.WalkOrder.Any(o =>
                o is not XPerson &&
                o.Position.X >= 0 && o.Position.Y >= 0 &&
                (o.TypeRecord?.Name?.Contains("School Bus", StringComparison.OrdinalIgnoreCase) ?? false));

            for (var step = 0; step < 3000 && !HasSchoolBus(); step++)
                StepTick();
            Assert.True(HasSchoolBus(), "Expected School Bus to arrive on House 5.");

            var busIds = world.WalkOrder
                .Where(o => o is not XPerson && (o.TypeRecord?.Name?.Contains("School Bus", StringComparison.OrdinalIgnoreCase) ?? false))
                .Select(o => o.Id)
                .ToHashSet();

            var parkedPath = SceneExporter.Export(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 1, viewLevel: 1, wallMode: "down", cameraOrientation: 0,
                state: animState, updates: updates);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(parkedPath, out var parkedScene));
            Assert.NotNull(parkedScene);
            Assert.NotNull(parkedScene!.VoxelMap);

            var parkedBusSprites = parkedScene.Sprites.Where(s => busIds.Contains(s.ObjectID)).ToArray();
            Assert.NotEmpty(parkedBusSprites);
            Assert.All(parkedBusSprites, s => Assert.Equal(true, s.DynamicShadow));

            long seq = 0;
            SceneExporter.DirectAnimationFrame? lastFrame = null;
            for (var step = 0; step < 5000 && HasSchoolBus(); step++)
            {
                StepTick();
                if (step % 25 == 0)
                {
                    lastFrame = SceneExporter.AnimationDirect(
                        lot, world, registry, gameDir, sessionDir,
                        house: 5, revision: 1, state: animState, sequence: ++seq, updates: updates,
                        viewLevel: 1, wallMode: "down", cameraOrientation: 0);
                }
            }
            Assert.False(HasSchoolBus(), "Expected School Bus to depart House 5.");

            lastFrame = SceneExporter.AnimationDirect(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 1, state: animState, sequence: ++seq, updates: updates,
                viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            Assert.NotNull(lastFrame);
            Assert.DoesNotContain(lastFrame!.Sprites, s => busIds.Contains(s.ObjectID));
            Assert.NotNull(lastFrame.VoxelMap);

            using var verifyProfile = SimsEngine.Tests.E2E.E2EHarness.CreateIsolatedProfile(gameDir, 5);
            using var verifyServer = SimsEngine.Tests.E2E.E2EHarness.StartServer(verifyProfile, house: 5);
            var verifyWorld = verifyServer.World!;
            verifyWorld.Clock.Restore(7, 58, 0);
            for (var step = 0; step < 3000; step++)
            {
                while (verifyWorld.HasVisibleBlockingDialog)
                {
                    var blocking = verifyWorld.DialogRecords.FirstOrDefault(d => d.Visible && d.Blocking && d.State < 2);
                    if (blocking is null) break;
                    verifyServer.HandleJson("dialogResponse", new { token = blocking.Token, code = (byte)0 });
                }
                verifyServer.BatchRun(1);
                if (verifyWorld.WalkOrder.Any(o => o is not XPerson && o.Position.X >= 0 && o.Position.Y >= 0 &&
                    (o.TypeRecord?.Name?.Contains("School Bus", StringComparison.OrdinalIgnoreCase) ?? false)))
                    break;
            }
            var withVehiclesPath = SceneExporter.Export(
                lot, verifyWorld, verifyWorld.ObjectRegistry!, gameDir, sessionDir,
                house: 5, revision: 10, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(withVehiclesPath, out var withVehiclesScene));
            foreach (var veh in verifyWorld.WalkOrder
                .Where(o => o is not XPerson && o.MultiTileMasterId == 0 &&
                    verifyWorld.ObjectRegistry!.Find((uint)(o.TypeRecord?.Key ?? 0)) is { } entry &&
                    string.Equals(entry.SemiGlobal, "CarGlobals", StringComparison.OrdinalIgnoreCase))
                .ToArray())
            {
                verifyWorld.RemoveCreatedObjectGroup(veh);
            }
            var withoutVehiclesPath = SceneExporter.Export(
                lot, verifyWorld, verifyWorld.ObjectRegistry!, gameDir, sessionDir,
                house: 5, revision: 11, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(withoutVehiclesPath, out var withoutVehiclesScene));
            Assert.True(withVehiclesScene!.VoxelMap!.Pixels.AsSpan().SequenceEqual(withoutVehiclesScene!.VoxelMap!.Pixels));

            var freshState = new SceneExporter.AnimationState();
            var postDepartPath = SceneExporter.Export(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 2, viewLevel: 1, wallMode: "down", cameraOrientation: 0,
                state: freshState, updates: updates);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(postDepartPath, out var freshPostDepartScene));
            Assert.NotNull(freshPostDepartScene);
            Assert.NotNull(freshPostDepartScene!.VoxelMap);

            var removable = world.WalkOrder.First(o =>
                o is not XPerson &&
                o.MultiTileMasterId == 0 &&
                o.Position.Height == 1 &&
                o.Position.X >= 16 && o.Position.Y >= 16 &&
                o[ObjectData.Hidden] == 0 &&
                (o[ObjectData.Flags] & 4) == 0 &&
                registry.Find((uint)(o.TypeRecord?.Key ?? 0)) is { } e &&
                e.Definition[ObjdField.BuildModeType] == 4);
            var preDeletePixels = freshPostDepartScene.VoxelMap.Pixels;
            world.RemoveCreatedObjectGroup(removable);
            updates++;

            var afterDeleteFrame = SceneExporter.AnimationDirect(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 2, state: freshState, sequence: 1, updates: updates,
                viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            Assert.NotNull(afterDeleteFrame);
            Assert.True(afterDeleteFrame!.VoxelMapUpdated);
            Assert.NotNull(afterDeleteFrame.VoxelMap);
            Assert.False(afterDeleteFrame.VoxelMap!.Pixels.AsSpan().SequenceEqual(preDeletePixels));

            var freshAfterDeletePath = SceneExporter.Export(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 3, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(freshAfterDeletePath, out var freshAfterDeleteScene));
            Assert.True(afterDeleteFrame.VoxelMap!.Pixels.AsSpan().SequenceEqual(freshAfterDeleteScene!.VoxelMap!.Pixels));
        }
        finally
        {
            InMemorySessionAssets.DisableAndClearRoot(sessionDir);
        }
    }

    [InstalledFact]
    public void House05_DiningTableKeepsItsConnectedShadowOnEveryTile()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir(5);
        var sessionDir = Path.Combine(Path.GetTempPath(), $"sims-table-shadow-{Guid.NewGuid():N}");
        InMemorySessionAssets.EnableRoot(sessionDir);

        try
        {
            using var profile = SimsEngine.Tests.E2E.E2EHarness.CreateIsolatedProfile(gameDir, 5);
            using var server = SimsEngine.Tests.E2E.E2EHarness.StartServer(profile, house: 5);
            var world = server.World!;
            var registry = world.ObjectRegistry!;
            var lot = new IffFile(File.ReadAllBytes(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")), "House05.iff");
            var path = SceneExporter.Export(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 1, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(path, out var scene));

            ObjectEntry? Entry(XObject item) => registry.Find((uint)(item.TypeRecord?.Key ?? 0));
            var table = world.WalkOrder.Where(item => Entry(item) is { } entry &&
                entry.Definition[ObjdField.MasterId] != 0 &&
                entry.File.Source.Contains("DiningTables.iff", StringComparison.OrdinalIgnoreCase)).ToArray();
            Assert.Equal(6, table.Length);

            var masks = scene!.Sprites
                .Where(sprite => sprite.Shadow is not null && table.Any(part => part.Id == sprite.ObjectID))
                .Select(sprite => sprite.Shadow!.Value)
                .Order();
            Assert.Equal([19, 38, 55, 76, 137, 205], masks);
        }
        finally
        {
            InMemorySessionAssets.DisableAndClearRoot(sessionDir);
        }
    }

    [InstalledFact]
    public void House05_RefrigeratorShadesTheFloorBeyondItsFootprint()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir(5);
        var sessionDir = Path.Combine(Path.GetTempPath(), $"sims-floor-occlusion-{Guid.NewGuid():N}");
        InMemorySessionAssets.EnableRoot(sessionDir);

        try
        {
            using var profile = SimsEngine.Tests.E2E.E2EHarness.CreateIsolatedProfile(gameDir, 5);
            using var server = SimsEngine.Tests.E2E.E2EHarness.StartServer(profile, house: 5);
            var world = server.World!;
            var registry = world.ObjectRegistry!;
            var lot = new IffFile(File.ReadAllBytes(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")), "House05.iff");
            var path = SceneExporter.Export(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 1, viewLevel: 1, wallMode: "down", cameraOrientation: 0);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(path, out var scene));

            var fridge = world.WalkOrder.First(item =>
                registry.Find((uint)(item.TypeRecord?.Key ?? 0)) is { } entry &&
                entry.File.Source.Contains("fridge", StringComparison.OrdinalIgnoreCase));
            var map = scene!.VoxelMap!;
            var size = map.Width / 4;
            var top = map.Height - (map.Height - map.Width - 256) / (512 + size) * size;
            var reached = 0;
            for (var y = (fridge.Position.Y / 16 - 1) * 8; y < (fridge.Position.Y / 16 + 2) * 8; y++)
            for (var x = (fridge.Position.X / 16 - 1) * 8; x < (fridge.Position.X / 16 + 2) * 8; x++)
            {
                var pixel = ((top + y) * map.Width + x) * 4;
                if (map.Pixels[pixel] <= 8 && map.Pixels[pixel + 2] >= 40) reached++;
            }
            Assert.True(reached >= 16, $"Only {reached} floor cells beyond the refrigerator's footprint are shaded");
        }
        finally
        {
            InMemorySessionAssets.DisableAndClearRoot(sessionDir);
        }
    }

    [InstalledFact]
    public void House05_ExcludesMultiTileDoorsFromVoxelHull_AndSealsStackedFirstFloorWallTops()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir(5);

        var sessionDir = Path.Combine(Path.GetTempPath(), $"sims-multistory-door-seal-{Guid.NewGuid():N}");
        InMemorySessionAssets.EnableRoot(sessionDir);

        try
        {
            using var profile = SimsEngine.Tests.E2E.E2EHarness.CreateIsolatedProfile(gameDir, 5);
            using var server = SimsEngine.Tests.E2E.E2EHarness.StartServer(profile, house: 5);
            var world = server.World!;
            var registry = world.ObjectRegistry!;
            var lot = new IffFile(File.ReadAllBytes(Path.Combine(gameDir, "UserData", "Houses", "House05.iff")), "House05.iff");
            var level2Path = SceneExporter.Export(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 1, viewLevel: 2, wallMode: "up", cameraOrientation: 0);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(level2Path, out var level2Scene));
            Assert.NotNull(level2Scene);

            Assert.DoesNotContain(level2Scene!.Sprites, s =>
                s.Junction is { Level: 1, Down: false, X: 26, Y: 25 or 26 or 27 });
            Assert.DoesNotContain(level2Scene.Sprites, s =>
                s.Junction is { Level: 1, Down: false, X: 24 or 25, Y: 24 });
            Assert.Contains(level2Scene.Sprites, s =>
                s.Junction is { Level: 1, Down: false, X: 26, Y: 21 or 22 });
            Assert.Contains(level2Scene.Sprites, s =>
                s.Wall is { Level: 1, X: 26, Y: 25 } &&
                level2Scene.Textures[s.Texture].File.EndsWith("-s.rgba", StringComparison.Ordinal));

            var withDoorsPixels = level2Scene.VoxelMap!.Pixels.ToArray();
            var multiTileDoor = world.WalkOrder.First(o =>
                o is not XPerson &&
                o.Position.Height == 1 &&
                registry.Find((uint)(o.TypeRecord?.Key ?? 0)) is { } entry &&
                entry.Definition[ObjdField.BuildModeType] == ushort.MaxValue &&
                entry.Definition[ObjdField.MasterId] != 0 &&
                registry.FindAlternativeType(entry)?.Definition[ObjdField.BuildModeType] == 1);
            var doorLead = multiTileDoor.MultiTileMasterId != 0
                ? world.ObjectById(multiTileDoor.MultiTileMasterId) ?? multiTileDoor
                : multiTileDoor;
            world.RemoveCreatedObjectGroup(doorLead);

            var withoutDoorPath = SceneExporter.Export(
                lot, world, registry, gameDir, sessionDir,
                house: 5, revision: 2, viewLevel: 2, wallMode: "up", cameraOrientation: 0);
            Assert.True(InMemorySessionAssets.TryGetPayload<SceneExporter.ExportedLotScene>(withoutDoorPath, out var withoutDoorScene));
            Assert.True(withDoorsPixels.AsSpan().SequenceEqual(withoutDoorScene!.VoxelMap!.Pixels));
        }
        finally
        {
            InMemorySessionAssets.DisableAndClearRoot(sessionDir);
        }
    }
}
