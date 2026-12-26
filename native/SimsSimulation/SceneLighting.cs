using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

internal static class SceneLighting
{
    internal record RGB(byte R, byte G, byte B);
    internal readonly record struct Room(int Id, bool Outside, int Ambient, int Daylight, byte R, byte G, byte B);
    internal record State(RGB Outside, Room[] Rooms, RGB Backdrop, int Minutes, int Phase, Light[]? Lights = null,
        Window[]? Windows = null);
    internal record Light(float X, float Y, float Toward, int Strength, int Level, bool Fire = false);
    internal record Window(int X, int Y, int Level, int Side = -1);

    internal enum FireLightKind
    {
        None = 0,
        Flame,
        Fireplace,
        Campfire,
        Torch,
        Candle,
    }

    private const uint CampfireGuid = 0xF0D9AE7Fu;

    private static readonly HashSet<uint> FireplaceGuids =
    [
        0x497A0C3Eu, 0x9D1A7773u, 0xD0814063u, // Fireplace - Cheap (+ Left, Right)
        0x8EAA68ADu, 0xD2C4735Cu, 0x34794586u, // Fireplace - Moderate (+ Left, Right)
        0x5D6B538Au, 0x72E724C8u, 0xAB2B356Cu, // Fireplace - Expensive (+ Left, Right)
        0xB5215809u, 0xB50A1003u, 0xB50B409Eu, // Fireplace - Very Expensive (+ Left, Right)
        0x3DEF46A0u, 0x14F36BBDu, 0x70C0617Cu, // Fireplace - Souvenir (+ Left, Right)
        0x3DEA8B15u, 0x3D9989D7u, 0xED2597B5u, 0x3D99C1DDu, // Fireplace - Lodge (+ Left, Middle, Right)
    ];

    private static readonly HashSet<uint> TorchGuids =
    [
        0xDA746262u, // Lamp - Floor - Animated - Tiki Torch
        0xA4E75CFFu, // Lamp - Floor - Animated - Torch
        0x00E22E1Eu, // Lamp - Sconce - Torch (Castle 1)
    ];

    private static readonly HashSet<uint> CandleGuids =
    [
        0xDA6132FFu, // Lamp - Floor - Animated - Candelabra
        0x19057C09u, // Lamp - Floor - Candle
        0xE1577BE5u, // Lamp - Wall - Candle
        0x98A0A6D6u, // Lamp - Table - Candle Dive Bar
        0xEA50C82Fu, // Lamp - Unleashed - Candle - Large
        0x4E665BF5u, // Lamp - Unleashed - Candle - Skull
        0xE53B581Au, // Lamp - Unleashed - Candle - Gold
        0x0C0D4574u, // Lamp - Unleashed - Candle - Black
        0xEE3F527Du, // Lamp - Table - Candle AOL
        0x3DBFC043u, // Menorah
        0xF9CA6B20u, // Jack-O-Lantern
    ];

    public static uint ObjectGuid(XObject item)
    {
        if (item.TypeRecord is { Key: not 0 } typeRecord)
            return unchecked((uint)typeRecord.Key);
        if (item.Definition.Length > (int)ObjdField.Guid2)
            return (uint)unchecked((ushort)item.Definition[(int)ObjdField.Guid1]) |
                   ((uint)unchecked((ushort)item.Definition[(int)ObjdField.Guid2]) << 16);
        return 0u;
    }

    public static FireLightKind FireKind(XObject item)
    {
        var guid = ObjectGuid(item);
        if (guid == unchecked((uint)BurnPrimitive.FireType))
            return FireLightKind.Flame;
        if ((item.Definition.Length > (int)ObjdField.BuildModeType &&
             item.Definition[(int)ObjdField.BuildModeType] == 5) ||
            item.TypeRecord?.AutonomyAlternativeTypeFlag == 5 ||
            FireplaceGuids.Contains(guid))
        {
            return FireLightKind.Fireplace;
        }
        if (guid == CampfireGuid)
            return FireLightKind.Campfire;
        if (TorchGuids.Contains(guid))
            return FireLightKind.Torch;
        if (CandleGuids.Contains(guid))
            return FireLightKind.Candle;
        return FireLightKind.None;
    }

    internal static int PreviewStrength(XObject item)
    {
        if (item[ObjectData.LightingContribution0100] != 0 || item[ObjectData.LightSource] != 1 ||
            (item[ObjectData.FlagField2] & 0x400) == 0 || (item.Definition[(int)ObjdField.FunctionFlags] & 0x80) == 0 ||
            item.Attributes.Length < 3 || item[ObjectData.Hidden] != 0 || item.RoomWord84 < 0 ||
            !InsideLot(item) || FireKind(item) != FireLightKind.None) return 0;
        return Math.Clamp((int)item.Attributes[2], 0, 100);
    }

    internal static State PreviewRooms(SimulationWorld world, State lighting)
    {
        var contributions = new Dictionary<(ushort Room, int Level), int>();
        foreach (var item in world.WalkOrder)
        {
            var strength = PreviewStrength(item);
            if (strength == 0) continue;
            var key = ((ushort)item.RoomWord84, item.Position.Height);
            contributions[key] = contributions.GetValueOrDefault(key) + strength;
        }
        if (contributions.Count == 0) return lighting;
        var rooms = (Room[])lighting.Rooms.Clone();
        foreach (var ((id, level), strength) in contributions)
        {
            if (id >= rooms.Length || rooms[id].Outside || !world.LotRoomMaps.TryGetValue(level, out var map)) continue;
            var area = Math.Max(1, map.RoomHalfArea(id, false));
            var gain = Math.Min(1f, strength * 0.01f * world.RoomScoreTuning.ObjectLightContributionFactor / area);
            var room = rooms[id];
            var value = Level(room.R / 255f + (1f - room.R / 255f) * gain);
            rooms[id] = room with { R = value, G = value, B = value };
        }
        return lighting with { Rooms = rooms };
    }

    public static bool IsLightSource(XObject item)
    {
        if (item is XPerson || item[ObjectData.Hidden] != 0 || item.RoomWord84 < 0 || !InsideLot(item))
            return false;
        var kind = FireKind(item);
        if (kind == FireLightKind.Flame)
            return true;
        if (kind == FireLightKind.Campfire && item.Attributes.Length >= 2 &&
            (item.Attributes[0] != 1 || item.Attributes[1] <= 0 || item.Attributes[1] >= 6))
        {
            return false;
        }
        return (item[ObjectData.FlagField2] & 0x400) != 0 &&
               item[ObjectData.LightingContribution0100] != 0 &&
               item[ObjectData.LightSource] == 1;
    }

    internal static (float X, float Y, int Strength, FireLightKind Kind)? ObjectLight(
        SimulationWorld world, XObject item, bool preview, ref HashSet<short>? emittedParts)
    {
        if (emittedParts?.Contains(item.Id) == true) return null;
        var strength = preview ? PreviewStrength(item) : 0;
        if (strength == 0 && !IsLightSource(item)) return null;
        var kind = FireKind(item);
        if (strength == 0) strength = LightStrength(item, kind);
        var x = item.Position.X / 16f;
        var y = item.Position.Y / 16f;
        if (kind is not (FireLightKind.None or FireLightKind.Fireplace) ||
            item.MultiTileMasterId == 0 && item.MultiTileNextId == 0) return (x, y, strength, kind);

        emittedParts ??= [];
        emittedParts.Add(item.Id);
        int count = 1;
        foreach (var part in world.MultiTileMembers(item))
        {
            if (part == item || part.Position.Height != item.Position.Height) continue;
            var partStrength = preview ? PreviewStrength(part) : 0;
            if (partStrength == 0 && !IsLightSource(part)) continue;
            if (FireKind(part) != kind || !emittedParts.Add(part.Id)) continue;
            x += part.Position.X / 16f;
            y += part.Position.Y / 16f;
            strength = Math.Max(strength, partStrength > 0 ? partStrength : LightStrength(part, kind));
            count++;
        }
        return (x / count, y / count, strength, kind);
    }

    public static int LightStrength(XObject item, FireLightKind kind)
    {
        var raw = (int)item[ObjectData.LightingContribution0100];
        return kind switch
        {
            FireLightKind.Flame => Math.Max(raw, 95),
            FireLightKind.Campfire => Math.Max(raw, 95),
            FireLightKind.Fireplace => Math.Max(raw, 85),
            FireLightKind.Torch => Math.Max(raw, 52),
            FireLightKind.Candle => Math.Clamp(Math.Max(raw, 28), 28, 44),
            _ => raw,
        };
    }

    public static float LightLiftFor(FireLightKind kind) => kind switch
    {
        FireLightKind.Flame => 0.85f,
        FireLightKind.Fireplace => 0.68f,
        FireLightKind.Campfire => 0.62f,
        FireLightKind.Torch => 1.45f,
        FireLightKind.Candle => 0.95f,
        _ => LightLift,
    };

    public static bool IsWindow(XObject item) =>
        item is not XPerson && (item[ObjectData.FlagField2] & 0x4000) != 0 && item.Position.X >= 0 && item.Position.Y >= 0;

    // 5 Sims 3D units above floor at 3 units per tile.
    public const float LightLift = 5f / 3f;

    private static bool InsideLot(XObject item)
    {
        var x = item.Position.X >> 4;
        var y = item.Position.Y >> 4;
        return x > 0 && y > 0 && x < LotGeometry.LotDimension - 1 && y < LotGeometry.LotDimension - 1;
    }

    [ThreadStatic]
    private static Room[]? s_roomScratch;

    // Hora (em minutos) usada só para a luz nos modos Comprar/Construir; null = hora real do jogo.
    private static int s_previewMinutes = -1;

    internal static int? PreviewMinutes
    {
        get => Volatile.Read(ref s_previewMinutes) is var minutes && minutes >= 0 ? minutes : null;
        set => Volatile.Write(ref s_previewMinutes, value is int minutes ? Math.Clamp(minutes, 0, 24 * 60 - 1) : -1);
    }

    internal static int EffectiveMinutes(SimulationWorld world) =>
        PreviewMinutes ?? world.Clock.Hour * 60 + world.Clock.Minute;

    // Mesma regra de SimulationClock.TimeOfDay.
    internal static int EffectivePhase(SimulationWorld world)
    {
        if (PreviewMinutes is not int minutes)
            return world.Clock.TimeOfDay;
        var hour = minutes / 60;
        return hour < 6 ? 2 : hour == 6 ? 3 : hour < 18 ? 0 : hour == 18 ? 1 : 2;
    }

    public static State? Build(SimulationWorld world, RoomMap? roomMap, short house, State? previous = null)
    {
        var allRoomIds = new SortedSet<ushort>();
        if (roomMap is not null)
        {
            foreach (var id in roomMap.RoomIds) allRoomIds.Add(id);
        }
        foreach (var map in world.LotRoomMaps.Values)
        {
            foreach (var id in map.RoomIds) allRoomIds.Add(id);
        }
        if (allRoomIds.Count == 0) return null;
        var phase = EffectivePhase(world);
        // Same daylight as the simulation, but for the Buy/Build time preview phase when one is chosen.
        var outside = Level(ClampSpriteLight(
            SimsEngine.World.RoomRuntimeScalarDefaults.DaylightForTimePhase(phase, world.RoomDaylightScalar), phase));
        var maxRoomId = Math.Max((int)allRoomIds.Max, RoomMap.NoRoom);
        var count = maxRoomId + 1;
        var rooms = s_roomScratch;
        if (rooms is null || rooms.Length < count) s_roomScratch = rooms = new Room[Math.Max(count, 256)];
        for (var id = 0; id < count; id++)
            rooms[id] = new Room(id, true, 0, 100, outside, outside, outside);
        foreach (var roomId in allRoomIds)
        {
            var id = (int)roomId;
            if (world.RoomIsOutside(checked((short)roomId)))
            {
                rooms[id] = new Room(id, true, 0, 100, outside, outside, outside);
                continue;
            }
            if (!world.PersonRoomMotiveEntries.TryGetValue(roomId, out var entry))
                throw new InvalidDataException($"Room {id} has no native room-motive record");
            var light = ClampSpriteLight(SimulationWorld.DisplayedRoomLight(entry), phase);
            var level = Level(light);
            rooms[id] = new Room(id, false, Math.Min(100, entry.LightingObjectCount140), 0, level, level, level);
        }
        var previousRooms = previous?.Rooms;
        var built = previousRooms is not null && previousRooms.AsSpan().SequenceEqual(rooms.AsSpan(0, count))
            ? previousRooms
            : rooms.AsSpan(0, count).ToArray();
        return new State(new RGB(outside, outside, outside), built, Backdrop(phase, house),
            EffectiveMinutes(world), phase);
    }

    private static float ClampSpriteLight(float room, int phase) =>
        Math.Clamp(room, 0.5f, phase == 0 ? 1f : 0.8f);

    private static RGB Backdrop(int phase, short house) => house == 99 ? new RGB(0x14, 0x14, 0x8c) : phase switch
    {
        0 => new RGB(0x73, 0x73, 0x73),
        1 or 3 => new RGB(0x40, 0x40, 0x40),
        _ => new RGB(0x1a, 0x1a, 0x1a),
    };

    private static byte Level(float light) => (byte)Math.Clamp((int)Math.Round(light * 255), 0, 255);
}
