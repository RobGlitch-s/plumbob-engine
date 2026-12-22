using SimsEngine.Formats;

namespace SimsEngine.Simulation;

public sealed partial class SimulationWorld
{
    public static bool IsWallArt(XObject item) =>
        item.RuntimeClass is ObjectClass.Object or ObjectClass.MultiTileObject &&
        (item[ObjectData.WallPlacementFlags] & 15) == 4 &&
        ((item[ObjectData.ExclusivePlacementFlags] & 2) != 0 || (item[ObjectData.Flags] & 0x14) != 0 ||
         (item.Definition[(int)ObjdField.FunctionFlags] & 32) != 0);

    public static ObjectPosition DiagonalMemberPosition(XObject anchor, XObject part, ObjectPosition at)
    {
        if (anchor.SavedMultiTileState is not { } root ||
            part.SavedMultiTileState is not { } state) return at;
        var delta = (state.Value0x194 - root.Value0x194) * 16;
        var facing = anchor[ObjectData.Direction] & 7;
        return new ObjectPosition(at.X + (facing is 0 or 2 ? delta : -delta),
            at.Y + (facing is 2 or 4 ? delta : -delta), at.Height);
    }

    private static bool IsWindowPart(XObject item) =>
        item.RuntimeClass == ObjectClass.Portal && (item[ObjectData.FlagField2] & 0xc000) == 0x4000 &&
        (item[ObjectData.WallPlacementFlags] & 15) is 1 or 4 && item.Definition[(int)ObjdField.WallStyle] == 22 &&
        item.Definition.Length > 81 && item.Definition[81] != 0;

    public static bool IsDoorPart(XObject item) =>
        item.RuntimeClass == ObjectClass.Portal && (item[ObjectData.FlagField2] & 0x8000) != 0 &&
        (item[ObjectData.WallPlacementFlags] & 15) is 1 or 4 &&
        (item.Definition[(int)ObjdField.WallStyle] is 3 or 5 or 6 or 15 ||
         item.Definition[(int)ObjdField.WallStyle] == 23 && item.Definition.Length > 81 && item.Definition[81] != 0);

    internal XObject? OppositeOpening(XObject item)
    {
        if (item.SavedMultiTileState is not { } a || !IsWindowPart(item) && !IsDoorPart(item)) return null;
        var lead = item.MultiTileMasterId == 0 ? item : ObjectById(item.MultiTileMasterId);
        var remaining = Objects.Count;
        for (var member = lead; member != null && remaining-- > 0; member = ObjectById(member.MultiTileNextId))
        {
            if (member.SavedMultiTileState is { } b && a.Value0x194 == b.Value0x194 &&
                Math.Abs(a.Value0x198 - b.Value0x198) == 1 && a.Value0x19C == b.Value0x19C &&
                (item[ObjectData.WallPlacementFlags] & 15) != (member[ObjectData.WallPlacementFlags] & 15) &&
                (IsDoorPart(item) ? IsDoorPart(member) : IsWindowPart(member))) return member;
            if (member.MultiTileNextId == 0 || member.MultiTileNextId == lead!.Id) break;
        }
        return null;
    }

    public int DiagonalMount(XObject item, ObjectPosition at)
    {
        var side = item[ObjectData.WallPlacementFlags] & 15;
        var dependent = side == 0 && item.MultiTileMasterId != 0 && item.SavedMultiTileState is { } part &&
            ObjectById(item.MultiTileMasterId) is { SavedMultiTileState: { } state } root && IsWallArt(root) &&
            state.Value0x198 == part.Value0x198 && state.Value0x19C == part.Value0x19C;
        if (side is not (1 or 4) && !dependent || !LotRoomMaps.TryGetValue(at.Height, out var map)) return 0;
        var diagonal = map.DiagonalKind(at.X >> 4, at.Y >> 4);
        return diagonal is 0x10 or 0x20 && (dependent || IsWallArt(item) || OppositeOpening(item) != null) ? diagonal : 0;
    }

    internal ObjectPosition? DiagonalDoorSide(XObject item, ObjectPosition at, int distance)
    {
        if (!IsDoorPart(item) || DiagonalMount(item, at) == 0) return null;
        var facing = (item[ObjectData.Direction] + ((item[ObjectData.WallPlacementFlags] & 15) == 1 ? 4 : 0)) & 7;
        return new ObjectPosition(at.X + (facing is 2 or 4 ? distance : -distance),
            at.Y + (facing is 4 or 6 ? distance : -distance), at.Height);
    }

    private bool CanMountDiagonal(XObject item, int x, int y, int level, int diagonal)
    {
        if ((item[ObjectData.Direction] & 3) != (diagonal == 0x10 ? 0 : 2)) return false;
        var root = item.MultiTileMasterId == 0 ? item.Id : item.MultiTileMasterId;
        foreach (var other in ObjectsAtTile(x, y, level))
        {
            if (other.Id == root || other.MultiTileMasterId == root || other is XPerson) continue;
            if (other[ObjectData.WallPlacementFlags] == 0) continue;
            if (IsWallArt(item) && IsWallArt(other) &&
                ((item[ObjectData.Direction] - other[ObjectData.Direction]) & 7) == 4) continue;
            LastPlacementFailureCode = 0x16;
            return false;
        }
        return true;
    }
}
