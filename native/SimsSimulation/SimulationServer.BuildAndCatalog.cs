using System.Buffers.Binary;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

internal sealed partial class SimulationServer
{

    private StockFinishes? StockOptions(ObjectEntry entry) =>
        StockFinishes.Find(entry.Guid) is { } options && Origins.ObjectPack(entry) != CatalogSample.CustomContent ? options : null;

    private UInt128 CatalogPaint(JsonElement request, ObjectEntry entry)
    {
        if (!request.TryGetProperty("finish", out var value)) return 0;
        if (!value.TryGetInt32(out int choice) || choice < 0)
            throw new ArgumentException("Choose a catalog finish.");
        if (choice == 0) return 0;
        if (StockOptions(entry) is not { } options || choice > options.Count)
            throw new ArgumentException("This finish is unavailable for this item.");
        return options.Paint(choice);
    }

    private XObject BuyObject(JsonElement request, out int catalogPrice)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing objects");
        if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active game dialog before editing objects");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Object editing requires an active household");

        var guid = request.TryGetProperty("guid", out var guidValue) && guidValue.TryGetUInt32(out var parsedGuid)
            ? parsedGuid : throw new ArgumentException("guid must be an unsigned 32-bit object GUID");
        var entry = registry?.Find(guid) ?? throw new ArgumentException("Object is not in the loaded catalog");
        if (!ObjectCatalog.TryGetEntry(entry, language, CurrentCatalogLotType(), out var catalogItem) || catalogItem is null)
            throw new ArgumentException("Object is not a supported catalog item");

        var paint = CatalogPaint(request, entry);
        var price = catalogItem.Price;
        catalogPrice = price;
        var autoPrepFloors = entry.Definition[ObjdField.RoomSort] == 0 && entry.Definition[ObjdField.BuildModeType] is 3 or 5;
        if (!autoPrepFloors && price > budget.ReadFamilyBudget()) throw new InvalidOperationException("Insufficient family funds");
        var x = Coordinate(request, "x");
        var y = Coordinate(request, "y");
        var level = request.TryGetProperty("level", out var levelValue) && levelValue.TryGetInt32(out var parsedLevel)
            ? parsedLevel : throw new ArgumentException("level must be an integer");
        var directionFlag = request.TryGetProperty("direction", out var directionValue) && directionValue.TryGetByte(out var parsedDirection)
            ? parsedDirection : throw new ArgumentException("direction must be 1, 4, 16 or 64");
        var direction = directionFlag switch
        {
            1 => 0,
            4 => 2,
            16 => 4,
            64 => 6,
            _ => throw new ArgumentException("direction must be 1, 4, 16 or 64"),
        };
        if (x < 0 || y < 0 || x >= LotWidth * 16 || y >= LotHeight * 16 || !LevelExists(level, Stories))
            throw new ArgumentException("Object position is outside the lot");

        IReadOnlyList<XObject>? group = null;
        XObject? item = null;
        var destination = new ObjectPosition(x, y, level);
        IffFile? previousLotBeforeFireplace = null;
        var lotBeforeBuy = lot;
        using var savedTypes = current.BeginSavedObjectTypeRegistrationScope();
        try
        {
            group = current.ObjectGroupFactory?.Invoke(unchecked((int)guid));
            if (group is { Count: 0 }) throw new ArgumentException("Object group could not be created");
            if (group is { Count: > 0 }) item = group[0];
            else
            {
                if (entry.Definition[ObjdField.MasterId] != 0)
                    throw new ArgumentException("Multi-tile object group creation is unavailable");
                item = current.ObjectFactory?.Invoke(unchecked((int)guid))
                    ?? throw new ArgumentException("Object definition could not be loaded");
                item.Position = new ObjectPosition(-16, -16, level);
                current.Add(item);
                current.InitializeCreatedObject(item);
            }
            var members = group ?? [item];
            foreach (var member in members) member.Recolour = paint;
            current.FaceCreatedObject(item, members, (short)direction);
            var buildMode = ObjectBuildModeType(item);
            if (!current.CanPlaceObjectFromEditor(item, destination, out var referenceObject, out var referenceSlot) &&
                !(buildMode == 3 && TryResolveStairUpperLandingDestination(current, item, members, destination, out destination, out referenceObject, out referenceSlot)))
            {
                if (buildMode is 3 or 5 && lot is { } currentLot &&
                    (TryPrepareFireplaceFloors(current, currentLot, item, members, destination, out var updatedLot, out var netFloorCost) ||
                     (buildMode == 3 && TryResolveStairUpperLandingWithFloorPrep(current, currentLot, item, members, destination, out destination, out updatedLot, out netFloorCost))))
                {
                    if (price + netFloorCost > budget.ReadFamilyBudget())
                        throw new InvalidOperationException("Insufficient family funds");
                    previousLotBeforeFireplace = currentLot;
                    RefreshWorldRoomMaps(current, updatedLot);
                    if (!current.CanPlaceObjectFromEditor(item, destination, out referenceObject, out referenceSlot))
                        throw new InvalidOperationException("Object cannot be placed at that position");
                    lot = updatedLot;
                    price += netFloorCost;
                    previousLotBeforeFireplace = null;
                }
                else
                {
                    if (price > budget.ReadFamilyBudget())
                        throw new InvalidOperationException("Insufficient family funds");
                    throw new InvalidOperationException("Object cannot be placed at that position");
                }
            }
            else if (price > budget.ReadFamilyBudget())
            {
                throw new InvalidOperationException("Insufficient family funds");
            }
            current.PlaceCreatedObjectFromEditor(item, destination, referenceObject, referenceSlot);
            ApplyPortalWallEdits(CapturePortalWallEdits(current, item, resetToDefault: false));
            if ((buildMode == 6 || destination.Height > 2) && lot is { } postBuyLot)
            {
                lot = LotTiles.RefreshStructuralFlags(postBuyLot, current.WalkOrder);
                RefreshWorldRoomMaps(current, lot);
            }
            var expenseType = buildMode == 0 ? 6 : 7;
            budget.AlterFamilyBudget(expenseType, price);
            savedTypes.Commit();
            lotValuationEdited = true;
            FlushPendingLotUpdates(current);
            var lead = MultiTileMembers(current, item).FirstOrDefault() ?? item;
            var token = new BuildObjectToken(lead.Id);
            liveTokens[lead.Id] = token;
            undoStack.Push(new BuildObjectEdit(token, guid, destination, directionFlag,
                price, expenseType, lotBeforeBuy, lot, Colour: paint));
            redoStack.Clear();
            return item;
        }
        catch
        {
            if (previousLotBeforeFireplace is not null)
            {
                lot = previousLotBeforeFireplace;
                RefreshWorldRoomMaps(current, previousLotBeforeFireplace);
            }
            if (group is { Count: > 0 }) current.RemoveCreatedObjectGroup(group[0]);
            else if (item is not null) current.Remove(item.Id);
            throw;
        }
    }

    private bool CanEditSim(XPerson sim) =>
        world is not null && IsHouseholdPerson(sim) && !IsVisitingAwayLot &&
        sim[PersonData.IsPersonAtWorkSchool] == 0 && sim[PersonData.JobData] == 0 &&
        sim[ObjectData.Hidden] == 0 && sim.Position.X >= 0 && sim.Position.Y >= 0 &&
        !world.OffLotTransit.ShouldHoldObjectTick(sim) && !world.NaturalDeathPending(sim) &&
        sim.ToddlerCarry is null && sim.Crib is null && sim.Potty is null && sim.Huggle is null && sim.Play is null &&
        sim.Story is null && !sim.NativeOutfitTransitionActive;

    private bool RecolourObject(JsonElement request)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded lot.");
        if (speed != 0 || viewerMode != 2) throw new InvalidOperationException("Switch to Buy Mode first.");
        if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active game dialog before editing objects");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Object editing requires an active household");
        if (!request.TryGetProperty("colour", out var value) || !value.TryGetInt32(out int rgb))
            throw new ArgumentException("Choose a colour.");
        if (!request.TryGetProperty("objectID", out var target) || !target.TryGetInt16(out short id) ||
            current.ObjectById(id) is not { } item || item is XPerson || !current.CanPickUpObject(item))
            throw new ArgumentException("Choose a furnishing.");
        var members = MultiTileMembers(current, item);
        var lead = members[0];
        if (registry?.Find(ResolveCatalogSpawnGuid(lead)) is not { } entry ||
            !ObjectCatalog.TryGetEntry(entry, language, CurrentCatalogLotType(), out var product) ||
            product is null || (product.Categories & 0xff) == 0)
            throw new ArgumentException("Choose a Buy Mode object.");
        UInt128 colour;
        if (rgb != 0 && request.TryGetProperty("texture", out var texture) && texture.GetString() is { } file)
        {
            var finish = animationState.Finish(file);
            var slot = finish?.Sample(request.GetProperty("pixel").GetInt32())
                ?? throw new ArgumentException("Choose a visible part of the object.");
            colour = finish!.Choose(lead.Recolour, rgb, slot);
        }
        else colour = MaterialFinish.Paint(lead.Recolour, rgb, null);
        if (lead.Recolour == colour) return false;
        if (!liveTokens.TryGetValue(lead.Id, out var token))
            liveTokens[lead.Id] = token = new BuildObjectToken(lead.Id);
        undoStack.Push(new RecolourEdit(token, lead.Recolour, colour));
        redoStack.Clear();
        foreach (var member in members) member.Recolour = colour;
        return true;
    }

    private object SellObject(JsonElement request)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing objects");
        if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active game dialog before editing objects");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Object editing requires an active household");
        var id = request.TryGetProperty("objectID", out var idValue) && idValue.TryGetInt16(out var parsedId)
            ? parsedId : throw new ArgumentException("objectID must be a 16-bit object id");
        var item = current.ObjectById(id);
        if (item is null || (item is XPerson && !current.CanSellObject(item))) throw new ArgumentException("Object cannot be sold");
        if (!current.CanSellObject(item)) throw new InvalidOperationException("Object cannot be sold");
        if (item is XPerson sim)
        {
            if (!CanEditSim(sim)) throw new InvalidOperationException("This Sim cannot be reset right now.");
            current.ResetPersonState(sim);
            foreach (var motive in new[] { Motive.Mood, Motive.Energy, Motive.Comfort, Motive.Hunger,
                         Motive.Hygiene, Motive.Bladder, Motive.Room, Motive.Social, Motive.Fun })
                sim[motive] = 100;
            sim[Motive.SleepState] = 0;
            ClearBuildHistory();
            return new { sold = true, reset = true, objectID = (int)id, guid = PersonGuid(sim), refund = 0,
                budget = budget.ReadFamilyBudget(), canUndo = false, canRedo = false };
        }
        var soldMembers = MultiTileMembers(current, item);
        var lead = soldMembers.FirstOrDefault() ?? item;
        var spawnGuid = ResolveCatalogSpawnGuid(lead);
        var leadPosition = lead.Position;
        var leadDirectionFlag = (byte)(1 << (lead[ObjectData.Direction] & 6));
        UInt128 soldColour = lead.Recolour;
        var soldState = soldMembers.Select(member => SoldObjectFields.Select(field => member[field]).ToArray()).ToArray();
        var lotBeforeSell = lot;
        var guid = unchecked((uint)(item.TypeRecord?.Key ?? 0));
        var buildMode = ObjectBuildModeType(item);
        var portalEdits = CapturePortalWallEdits(current, item, resetToDefault: true);
        var baseRefund = current.SellObject(item);
        foreach (var member in soldMembers) audio?.RemoveOwner(member.Id);
        audio?.RemoveOwner(item.Id);
        ApplyPortalWallEdits(portalEdits);
        if ((buildMode == 6 || leadPosition.Height > 2) && lot is { } postSellLot)
        {
            lot = LotTiles.RefreshStructuralFlags(postSellLot, current.WalkOrder);
            RefreshWorldRoomMaps(current, lot);
        }
        var refund = SimulationWorld.HandResaleValue(baseRefund, buildMode);
        var expenseType = buildMode == 0 ? 6 : 7;
        budget.AlterFamilyBudget(expenseType, -refund);
        lotValuationEdited = true;
        FlushPendingLotUpdates(current);
        if (!liveTokens.Remove(lead.Id, out var token))
            token = new BuildObjectToken(lead.Id);
        undoStack.Push(new BuildObjectEdit(token, spawnGuid, leadPosition, leadDirectionFlag,
            -refund, expenseType, lotBeforeSell, lot, soldState, soldColour));
        redoStack.Clear();
        return new { sold = true, objectID = (int)id, guid, refund, budget = budget.ReadFamilyBudget(), canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0 };
    }

    private uint ResolveCatalogSpawnGuid(XObject lead)
    {
        var tileGuid = unchecked((uint)(lead.TypeRecord?.Key ?? 0));
        if (registry is not null &&
            registry.ByGuid.TryGetValue(tileGuid, out var entry) &&
            entry.Definition[ObjdField.MasterId] is var masterId and not 0 &&
            entry.Definition[ObjdField.SubIndex] != ushort.MaxValue)
        {
            var root = registry.Entries.FirstOrDefault(candidate =>
                ReferenceEquals(candidate.File, entry.File) &&
                candidate.Definition[ObjdField.MasterId] == masterId &&
                candidate.Definition[ObjdField.SubIndex] == ushort.MaxValue);
            if (root is not null) return root.Guid;
        }
        return tileGuid;
    }

    private static List<XObject> MultiTileMembers(SimulationWorld current, XObject item)
    {
        var lead = item.MultiTileMasterId == 0 ? item : current.ObjectById(item.MultiTileMasterId) ?? item;
        var members = new List<XObject>();
        var visited = new HashSet<short>();
        for (var part = lead; part is not null && visited.Add(part.Id);)
        {
            members.Add(part);
            part = part.MultiTileNextId == 0 ? null : current.ObjectById(part.MultiTileNextId);
        }
        return members;
    }

    private static List<(int Level, int OwnerX, int OwnerY, byte Bit, byte Style)> CapturePortalWallEdits(
        SimulationWorld current, XObject item, bool resetToDefault)
    {
        var edits = new List<(int Level, int OwnerX, int OwnerY, byte Bit, byte Style)>();
        if (item.RuntimeClass != ObjectClass.Portal) return edits;
        foreach (var member in MultiTileMembers(current, item))
        {
            if (member.Definition is not { Length: > (int)ObjdField.WallStyle }) continue;
            var sourceWallStyle = member.Definition[(int)ObjdField.WallStyle];
            if (sourceWallStyle == 0 || current.DiagonalMount(member, member.Position) != 0) continue;
            var localMask = member[ObjectData.WallPlacementFlags] & 5;
            var wallBit = localMask switch { 1 => 2u, 4 => 8u, _ => 0u };
            if (wallBit == 0) continue;
            wallBit = SimulationWorld.RotatePlacementWallBit(wallBit, (member[ObjectData.Direction] & 7) / 2);
            var tileX = member.Position.X >> 4;
            var tileY = member.Position.Y >> 4;
            var level = member.Position.Height;
            if (level is < 1 or > LotGeometry.MaxSupportedStories || tileX <= 0 || tileY <= 0 || tileX >= LotWalls.Size - 1 || tileY >= LotWalls.Size - 1)
                continue;
            var (ownerX, ownerY, bit) = wallBit switch
            {
                1u => (tileX, tileY, (byte)1),
                2u => (tileX, tileY, (byte)2),
                4u => (tileX + 1, tileY, (byte)1),
                8u => (tileX, tileY + 1, (byte)2),
                _ => (-1, -1, (byte)0),
            };
            if (bit == 0 || ownerX < 0 || ownerY < 0 || ownerX >= LotWalls.Size || ownerY >= LotWalls.Size) continue;
            var style = resetToDefault ? (byte)1 : unchecked((byte)sourceWallStyle);
            edits.Add((level, ownerX, ownerY, bit, style));
        }
        return edits;
    }

    private void ApplyPortalWallEdits(IReadOnlyList<(int Level, int OwnerX, int OwnerY, byte Bit, byte Style)> edits)
    {
        if (edits.Count == 0 || lot is not { } currentLot) return;
        currentLot = ApplyPortalWallEditsToLot(currentLot, edits, out var anyChanged);
        lot = currentLot;
        if (anyChanged && world is { } activeWorld) RefreshWorldRoomMaps(activeWorld, currentLot);
    }

    private static IffFile ApplyPortalWallEditsToLot(
        IffFile currentLot,
        IEnumerable<(int Level, int OwnerX, int OwnerY, byte Bit, byte Style)> edits,
        out bool anyChanged)
    {
        anyChanged = false;
        foreach (var group in edits.GroupBy(edit => edit.Level))
        {
            if (group.Key is < 1 or > LotGeometry.MaxSupportedStories) continue;
            if (!LotWalls.HasStoredArray(currentLot, group.Key)) continue;
            var walls = LotWalls.Read(currentLot, group.Key);
            var changed = false;
            foreach (var (_, ownerX, ownerY, bit, style) in group)
            {
                var cell = walls[ownerX, ownerY];
                if ((cell[0] & bit) == 0) continue;
                var styleIndex = bit == 1 ? 2 : 3;
                if (cell[styleIndex] == style) continue;
                cell[styleIndex] = style;
                changed = true;
            }
            if (changed)
            {
                currentLot = walls.WriteTo(currentLot);
                anyChanged = true;
            }
        }
        return currentLot;
    }

    private sealed class QuotingFamilyBudget(IFamilyBudget funds) : IFamilyBudget
    {
        public int ReadFamilyBudget() => funds.ReadFamilyBudget();
        public void AlterFamilyBudget(int expenseType, int amount) { }
    }

    private bool foundationQuoteOnly;

    private static int DefaultBasementFloor(FloorCatalog catalog) =>
        catalog.Patterns.Where(pattern => pattern is > 0 and < 256 && catalog.Price(pattern) > 0)
            .OrderBy(catalog.Price).ThenBy(pattern => pattern).DefaultIfEmpty(1).First();

    private object FoundationPreview(JsonElement request)
    {
        var command = request.TryGetProperty("command", out var commandValue) ? commandValue.GetString() : null;
        if (command is not ("FOUNDATION_RECT" or "FOUNDATION_ERASE" or "FOUNDATION_STEPS" or "FOUNDATION_STEPS_ERASE" or "FOUNDATION_HOUSE" or "FOUNDATION_HOUSE_ERASE" or "BASEMENT_RECT" or "BASEMENT_ERASE"))
            throw new ArgumentException("Unsupported foundation preview command");
        foundationQuoteOnly = true;
        try
        {
            return ArchitectureCommand(request);
        }
        finally
        {
            foundationQuoteOnly = false;
        }
    }

    private sealed class UnconstrainedFamilyBudget : IFamilyBudget
    {
        public int ReadFamilyBudget() => int.MaxValue / 2;
        public void AlterFamilyBudget(int expenseType, int amount) { }
    }

    // Fireplace floor prep: PlacementFlags 0x0001 skips clearing blocking floors; 0x0200 skips adding support floor pattern 1.
    private bool TryPrepareFireplaceFloors(SimulationWorld current, IffFile currentLot, XObject lead,
        IReadOnlyList<XObject> members, ObjectPosition destination, out IffFile updatedLot, out int netFloorCost)
    {
        updatedLot = currentLot;
        netFloorCost = 0;

        var refreshedForFireplace = LotTiles.RefreshStructuralFlags(currentLot, current.WalkOrder);
        var catalog = floorCatalog ??= FloorCatalog.Open(game, language);
        var terrain = LotTerrain.Read(refreshedForFireplace);
        var pool = LotPool.Read(refreshedForFireplace);
        var lotTiles = LotTiles.Read(refreshedForFireplace);
        var water = LotWater.Read(refreshedForFireplace);
        var floorsByLevel = new Dictionary<int, LotFloors>();
        var wallsByLevel = new Dictionary<int, LotWalls>();
        var tempBudget = new UnconstrainedFamilyBudget();
        var toolsByLevel = new Dictionary<int, FloorTool>();

        (LotFloors Floors, FloorTool Tool) EnsureLevelTools(int lvl)
        {
            if (!floorsByLevel.TryGetValue(lvl, out var fl))
            {
                fl = LotFloors.Read(refreshedForFireplace, lvl);
                var wl = LotWalls.Read(refreshedForFireplace, lvl);
                floorsByLevel[lvl] = fl;
                wallsByLevel[lvl] = wl;
                toolsByLevel[lvl] = new FloorTool(current, fl, catalog, tempBudget, terrain, pool, lotTiles, wl, water);
            }
            return (fl, toolsByLevel[lvl]);
        }

        var rootState = lead.SavedMultiTileState;
        var rootOffsetX = (members.Count > 1 ? rootState?.Value0x1A0 ?? 0 : 0) << 4;
        var rootOffsetY = (members.Count > 1 ? rootState?.Value0x1A4 ?? 0 : 0) << 4;
        var rootOffsetLevel = members.Count > 1 ? rootState?.Value0x1A8 ?? 0 : 0;
        var maxPrepStory = Math.Min(LotGeometry.MaxSupportedStories,
            Math.Max(2, LotTiles.BuiltStories(refreshedForFireplace, current.WalkOrder) + (ObjectBuildModeType(lead) == 3 ? 1 : 0)));
        var anyChanged = false;

        foreach (var member in members)
        {
            var state = member.SavedMultiTileState;
            var memberX = (destination.X - rootOffsetX + ((state?.Value0x1A0 ?? 0) << 4)) >> 4;
            var memberY = (destination.Y - rootOffsetY + ((state?.Value0x1A4 ?? 0) << 4)) >> 4;
            var memberLevel = LotGeometry.OffsetLevel(destination.Height, (state?.Value0x1A8 ?? 0) - rootOffsetLevel);
            if (memberX < 1 || memberY < 1 || memberX >= LotFloors.Size - 1 || memberY >= LotFloors.Size - 1 || memberLevel < 1)
                return false;

            var placementFlags = unchecked((ushort)member[ObjectData.PlacementFlags]);
            if (memberLevel <= maxPrepStory || LotGeometry.IsBasement(memberLevel))
            {
                var (floors, floorTool) = EnsureLevelTools(memberLevel);
                if ((placementFlags & 1) == 0 && floors[memberX, memberY] != 0)
                {
                    if (!floorTool.Tile(memberX, memberY, 0, out var erased) || !erased)
                        return false;
                    anyChanged = true;
                }
                if (memberLevel > 1 && (placementFlags & 0x200) == 0 && floors[memberX, memberY] == 0)
                {
                    if (!lotTiles.Buildable(memberX, memberY, memberLevel) ||
                        !floorTool.Tile(memberX, memberY, 1, out var added) || !added)
                        return false;
                    anyChanged = true;
                }
            }
            else if ((placementFlags & 0x200) == 0)
            {
                return false;
            }
        }

        if (!anyChanged) return false;
        netFloorCost = toolsByLevel.Values.Sum(static t => t.Pending);
        var nextLot = currentLot;
        foreach (var lvl in floorsByLevel.Keys.Order())
        {
            nextLot = wallsByLevel[lvl].WriteTo(floorsByLevel[lvl].WriteTo(nextLot));
        }
        updatedLot = LotTiles.RefreshStructuralFlags(pool.WriteTo(nextLot), current.WalkOrder);
        return true;
    }

    private int ObjectBuildModeType(XObject item)
    {
        if (item.Definition is { Length: > (int)ObjdField.RoomSort } && item.Definition[(int)ObjdField.RoomSort] != 0)
            return 0;
        if (item.Definition is { Length: > (int)ObjdField.BuildModeType } &&
            item.Definition[(int)ObjdField.BuildModeType] is >= 1 and <= 7 and var direct)
            return direct;
        if (item.TypeRecord?.AutonomyAlternativeTypeFlag is >= 1 and <= 7 and var altFlag)
            return altFlag;
        var guid = unchecked((uint)(item.TypeRecord?.Key ?? 0));
        if (registry?.Find(guid) is not { } objectEntry) return 0;
        if (objectEntry.Definition[ObjdField.RoomSort] != 0) return 0;
        var buildMode = (int)objectEntry.Definition[ObjdField.BuildModeType];
        if (buildMode is >= 1 and <= 7) return buildMode;
        var master = objectEntry.Definition[ObjdField.MasterId];
        if (master != 0 && registry.FindAlternativeType(objectEntry) is { } alt && alt.Definition[ObjdField.RoomSort] == 0)
            buildMode = alt.Definition[ObjdField.BuildModeType];
        return buildMode is >= 1 and <= 7 ? buildMode : 0;
    }

    private ObjectEntry? ResolveCatalogEntry(SimulationWorld current, XObject item)
    {
        if (registry is null) return null;
        var lead = MultiTileMembers(current, item).FirstOrDefault() ?? item;
        var guid = unchecked((uint)(lead.TypeRecord?.Key ?? item.TypeRecord?.Key ?? 0));
        if (registry.Find(guid) is not { } entry) return null;
        return registry.FindAlternativeType(entry) ?? entry;
    }

    private string ObjectCatalogName(SimulationWorld current, XObject item)
    {
        if (ResolveCatalogEntry(current, item) is { } masterEntry &&
            masterEntry.CatalogString(0, language) is { Length: > 0 } catalogTitle)
            return catalogTitle;
        var lead = MultiTileMembers(current, item).FirstOrDefault() ?? item;
        if (lead.TypeRecord?.CatalogName is { Length: > 0 } leadName) return leadName;
        if (item.TypeRecord?.CatalogName is { Length: > 0 } itemName) return itemName;
        return "";
    }

    private object? ObjectDisposePreview(SimulationWorld current, XObject item)
    {
        if (item is XPerson sim) return images?.Portrait(current, sim);
        if (ResolveCatalogEntry(current, item) is { } masterEntry &&
            ObjectCatalog.CatalogPreview(masterEntry, SceneDirectory) is { } preview)
            return preview;
        if (registry is not null)
        {
            var guid = unchecked((uint)(item.TypeRecord?.Key ?? 0));
            if (registry.Find(guid) is { } entry &&
                ObjectCatalog.CatalogPreview(entry, SceneDirectory) is { } fallbackPreview)
                return fallbackPreview;
        }
        return images?.ItemIcon(unchecked((uint)(item.TypeRecord?.Key ?? 0)));
    }

    private void FlushPendingLotUpdates(SimulationWorld current)
    {
        for (var pass = 0; pass < 2; pass++)
        {
            current.AdvanceSimulationTick(new SimulationClockControl(0, 0, 0), 0, current.Clock.Ticks);
            LogNewThreadErrors();
        }
    }

    private bool TryResolveStairUpperLandingDestination(
        SimulationWorld current,
        XObject lead,
        IReadOnlyList<XObject> members,
        ObjectPosition hoveredDestination,
        out ObjectPosition resolvedDestination,
        out XObject? referenceObject,
        out int referenceSlot)
    {
        resolvedDestination = hoveredDestination;
        referenceObject = null;
        referenceSlot = -1;
        if (members.Count < 2 || !LevelExists(LotGeometry.OffsetLevel(hoveredDestination.Height, -1), Stories))
            return false;

        var rootState = lead.SavedMultiTileState;
        var rootOffsetX = rootState?.Value0x1A0 ?? 0;
        var rootOffsetY = rootState?.Value0x1A4 ?? 0;
        var rootOffsetLevel = rootState?.Value0x1A8 ?? 0;

        foreach (var member in members)
        {
            var state = member.SavedMultiTileState;
            if (state is null) continue;
            var relLevel = (state.Value0x1A8 ?? 0) - rootOffsetLevel;
            if (relLevel != 1) continue;
            var placementFlags = unchecked((ushort)member[ObjectData.PlacementFlags]);
            if ((placementFlags & 2) != 0) continue;

            var dx = (state.Value0x1A0 - rootOffsetX) << 4;
            var dy = (state.Value0x1A4 - rootOffsetY) << 4;
            var candidate = new ObjectPosition(
                hoveredDestination.X - dx,
                hoveredDestination.Y - dy,
                LotGeometry.OffsetLevel(hoveredDestination.Height, -1));
            if (candidate.X < 0 || candidate.Y < 0 || candidate.X >= LotWidth * 16 || candidate.Y >= LotHeight * 16)
                continue;
            if (current.CanPlaceObjectFromEditor(lead, candidate, out referenceObject, out referenceSlot))
            {
                resolvedDestination = candidate;
                return true;
            }
        }

        return false;
    }

    private bool TryResolveStairUpperLandingWithFloorPrep(
        SimulationWorld current,
        IffFile currentLot,
        XObject lead,
        IReadOnlyList<XObject> members,
        ObjectPosition hoveredDestination,
        out ObjectPosition resolvedDestination,
        out IffFile updatedLot,
        out int netFloorCost)
    {
        resolvedDestination = hoveredDestination;
        updatedLot = currentLot;
        netFloorCost = 0;
        if (members.Count < 2 || !LevelExists(LotGeometry.OffsetLevel(hoveredDestination.Height, -1), Stories))
            return false;

        var rootState = lead.SavedMultiTileState;
        var rootOffsetX = rootState?.Value0x1A0 ?? 0;
        var rootOffsetY = rootState?.Value0x1A4 ?? 0;
        var rootOffsetLevel = rootState?.Value0x1A8 ?? 0;

        foreach (var member in members)
        {
            var state = member.SavedMultiTileState;
            if (state is null) continue;
            var relLevel = (state.Value0x1A8 ?? 0) - rootOffsetLevel;
            if (relLevel != 1) continue;
            var placementFlags = unchecked((ushort)member[ObjectData.PlacementFlags]);
            if ((placementFlags & 2) != 0) continue;

            var dx = (state.Value0x1A0 - rootOffsetX) << 4;
            var dy = (state.Value0x1A4 - rootOffsetY) << 4;
            var candidate = new ObjectPosition(
                hoveredDestination.X - dx,
                hoveredDestination.Y - dy,
                LotGeometry.OffsetLevel(hoveredDestination.Height, -1));
            if (candidate.X < 0 || candidate.Y < 0 || candidate.X >= LotWidth * 16 || candidate.Y >= LotHeight * 16)
                continue;
            if (!TryPrepareFireplaceFloors(current, currentLot, lead, members, candidate, out var candLot, out var candCost))
                continue;
            try
            {
                RefreshWorldRoomMaps(current, candLot);
                if (current.CanPlaceObjectFromEditor(lead, candidate, out _, out _))
                {
                    resolvedDestination = candidate;
                    updatedLot = candLot;
                    netFloorCost = candCost;
                    return true;
                }
            }
            finally
            {
                RefreshWorldRoomMaps(current, currentLot);
            }
        }

        return false;
    }

    private IReadOnlyDictionary<int, RoomMap> ReadRoomMaps(IffFile currentLot)
    {
        var minLevels = Math.Min(LotGeometry.MaxSupportedStories,
            Math.Max(2, LotTiles.BuiltStories(currentLot, world?.WalkOrder) + 1));
        if (world is { } current)
        {
            current.RoomManagerRecordsLoaded = false;
            current.LotRoomMaps.Clear();
            current.LotRoomLightMaps.Clear();
            current.PersonRoomMotiveEntries.Clear();
            var simVersion = Math.Max(current.SavedSimulationState?.Version ?? 0, 0x35);
            current.PlacementEligibilityGrids[1] = SavedLotObjectLoader.ReadPlacementEligibilityGrid(currentLot, simVersion);
        }
        return SavedLotObjectLoader.ReadRoomMaps(currentLot, world?.SavedSimulationState?.Version ?? 0, minLevels);
    }

    private void RefreshWorldRoomMaps(SimulationWorld current, IffFile currentLot)
    {
        current.LotTerrain = currentLot.Find(ResourceType.Parse("Arry"), 0) is not null
            ? LotTerrain.Read(currentLot)
            : null;
        current.LotFoundation = LotFoundation.Read(currentLot);
        current.LotTileFlags = EffectiveLotTiles(currentLot, current);
        current.LoadRoomMaps(ReadRoomMaps(currentLot));
        current.RefreshSavedPortalWallStyles();
        if (!LevelExists(viewLevel, Stories))
        {
            viewLevel = FallbackViewLevel(Stories);
            ClearCutaway();
        }
    }

    private FloorCatalog? floorCatalog;
    private WallCatalog? wallCatalogCache;
    private WallpaperCatalog? wallpaperCatalogCache;

    private static (int EffectivePattern, Dictionary<ushort, string>? UpdatedMap) ResolveDynamicLotMaterial(
        IffFile currentLot,
        ResourceType mapType,
        int requestedPattern,
        IReadOnlyList<DynamicMaterialEntry> catalogEntries,
        Action<int>? ensureDynamicPrice)
    {
        if (requestedPattern is < 256 or >= 65534)
            return (requestedPattern, null);

        var entry = catalogEntries.FirstOrDefault(e => e.PatternId == requestedPattern);
        if (entry is null)
            return (requestedPattern, null);

        var map = SceneExporter.ReadLotMaterialMap(currentLot, mapType);
        foreach (var (existingId, existingName) in map)
        {
            if (string.Equals(existingName, entry.FileName, StringComparison.OrdinalIgnoreCase))
            {
                ensureDynamicPrice?.Invoke(existingId);
                return (existingId, map);
            }
        }

        ushort chosenId;
        if (!map.ContainsKey((ushort)requestedPattern))
        {
            chosenId = (ushort)requestedPattern;
        }
        else
        {
            ushort candidate = 256;
            while (candidate < 65534 && (map.ContainsKey(candidate) || catalogEntries.Any(c => c.PatternId == candidate && map.ContainsKey(candidate))))
                candidate++;
            chosenId = candidate;
            ensureDynamicPrice?.Invoke(chosenId);
        }

        map[chosenId] = entry.FileName;
        return (chosenId, map);
    }

    private object Architecture(JsonElement request) => ArchitectureCommand(request);

    internal interface IBuildHistoryEntry
    {
        int Charge { get; }
    }

    private sealed class BuildObjectToken(short currentId)
    {
        public short CurrentId { get; set; } = currentId;
    }

    private sealed record DemolishedOpeningRecord(BuildObjectToken Token, uint Guid, ObjectPosition Position,
        byte DirectionFlag, short SavedCurrentValue,
        IReadOnlyList<(int Level, int OwnerX, int OwnerY, byte Bit, byte Style)> ResetWallEdits);

    private sealed record ArchitectureEdit(IffFile Before, IffFile After, int Charge, string? StrokeId = null,
        IReadOnlyList<DemolishedOpeningRecord>? DemolishedOpenings = null) : IBuildHistoryEntry;
    private static readonly ObjectData[] SoldObjectFields =
    [
        ObjectData.CurrentValue, ObjectData.RepairState, ObjectData.DirtyLevel, ObjectData.Graphic,
        ObjectData.BirthYear, ObjectData.BirthMonth, ObjectData.BirthDay, ObjectData.BirthHour, ObjectData.BirthMinute,
        ObjectData.SimAge, ObjectData.AgeInMonths,
    ];
    private sealed record BuildObjectEdit(BuildObjectToken Token, uint Guid, ObjectPosition Position, byte DirectionFlag,
        int Charge, int ExpenseType, IffFile? LotBefore, IffFile? LotAfter, short[][]? SoldState = null, UInt128 Colour = default) : IBuildHistoryEntry;
    private sealed record RecolourEdit(BuildObjectToken Token, UInt128 Before, UInt128 After) : IBuildHistoryEntry
    {
        public int Charge => 0;
    }
    private sealed record BuildMoveEdit(BuildObjectToken Token, ObjectPosition OldPosition, byte OldDirectionFlag,
        ObjectPosition NewPosition, byte NewDirectionFlag, IffFile? LotBefore, IffFile? LotAfter) : IBuildHistoryEntry
    {
        public int Charge => 0;
    }

    private readonly Stack<IBuildHistoryEntry> undoStack = new();
    private readonly Stack<IBuildHistoryEntry> redoStack = new();
    private readonly Dictionary<short, BuildObjectToken> liveTokens = new();

    private void ClearBuildHistory()
    {
        undoStack.Clear();
        redoStack.Clear();
        liveTokens.Clear();
    }

    private XObject CreateAndPlaceBuildObject(SimulationWorld current, uint guid, ObjectPosition destination,
        byte directionFlag, IffFile? lotWithFloors)
    {
        var direction = directionFlag switch
        {
            1 => 0,
            4 => 2,
            16 => 4,
            64 => 6,
            _ => throw new ArgumentException("direction must be 1, 4, 16 or 64"),
        };
        IReadOnlyList<XObject>? group = null;
        XObject? item = null;
        var previousLot = lot;
        using var savedTypes = current.BeginSavedObjectTypeRegistrationScope();
        try
        {
            group = current.ObjectGroupFactory?.Invoke(unchecked((int)guid));
            if (group is { Count: 0 }) throw new ArgumentException("Object group could not be created");
            if (group is { Count: > 0 }) item = group[0];
            else
            {
                item = current.ObjectFactory?.Invoke(unchecked((int)guid))
                    ?? throw new ArgumentException("Object definition could not be loaded");
                item.Position = new ObjectPosition(-16, -16, destination.Height);
                current.Add(item);
                current.InitializeCreatedObject(item);
            }
            var members = group ?? [item];
            current.FaceCreatedObject(item, members, (short)direction);
            // Validate against current lot first so portal wall state stays intact; only swap lotWithFloors if placement fails.
            if (!current.CanPlaceObjectFromEditor(item, destination, out var referenceObject, out var referenceSlot))
            {
                if (lotWithFloors is not null && !ReferenceEquals(lot, lotWithFloors))
                {
                    lot = lotWithFloors;
                    RefreshWorldRoomMaps(current, lotWithFloors);
                    if (!current.CanPlaceObjectFromEditor(item, destination, out referenceObject, out referenceSlot))
                        throw new InvalidOperationException("Object cannot be placed at that position");
                }
                else
                {
                    throw new InvalidOperationException("Object cannot be placed at that position");
                }
            }
            current.PlaceCreatedObjectFromEditor(item, destination, referenceObject, referenceSlot);
            ApplyPortalWallEdits(CapturePortalWallEdits(current, item, resetToDefault: false));
            savedTypes.Commit();
            return item;
        }
        catch
        {
            if (previousLot is not null && !ReferenceEquals(lot, previousLot))
            {
                lot = previousLot;
                RefreshWorldRoomMaps(current, previousLot);
            }
            if (group is { Count: > 0 }) current.RemoveCreatedObjectGroup(group[0]);
            else if (item is not null) current.Remove(item.Id);
            throw;
        }
    }

    private object RoofSettings(JsonElement request)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        var currentLot = lot ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing architecture");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Architecture editing requires an active household");
        var roof = LotRoof.Read(currentLot);
        var styles = LotRoof.Styles(game);
        var changed = false;
        if (request.TryGetProperty("style", out var styleValue))
        {
            string? name = styleValue.ValueKind switch
            {
                JsonValueKind.Number when styleValue.TryGetInt32(out var index) && index >= 0 && index < styles.Count => styles[index],
                JsonValueKind.String => styles.FirstOrDefault(item => string.Equals(item, styleValue.GetString(), StringComparison.OrdinalIgnoreCase)),
                _ => null,
            };
            if (name is null) throw new ArgumentException("Roof style is not installed");
            changed |= roof.SetStyle(name);
        }
        if (request.TryGetProperty("pitch", out var pitchValue))
        {
            if (pitchValue.ValueKind != JsonValueKind.Number || !pitchValue.TryGetSingle(out var pitch) || !float.IsFinite(pitch))
                throw new ArgumentException("Roof pitch must be a finite number");
            changed |= roof.SetPitch(pitch);
        }
        var plan = LotRoofPlan.Read(currentLot);
        var planChanged = false;
        if (request.TryGetProperty("auto", out var autoValue))
        {
            if (autoValue.ValueKind != JsonValueKind.Number || !autoValue.TryGetInt32(out var autoIndex) ||
                autoIndex is < 0 or > (int)AutoRoofStyle.None)
                throw new ArgumentException("Unknown automatic roof style");
            planChanged |= plan.SetAuto((AutoRoofStyle)autoIndex);
        }
        if (request.TryGetProperty("trim", out var trimValue))
        {
            if (trimValue.ValueKind != JsonValueKind.Number || !trimValue.TryGetInt32(out var trimIndex) ||
                trimIndex is < 0 or > (int)RoofTrim.Thick)
                throw new ArgumentException("Unknown roof trim");
            planChanged |= plan.SetTrim((RoofTrim)trimIndex);
        }
        if (request.TryGetProperty("trimColor", out var trimColorValue))
        {
            if (trimColorValue.ValueKind != JsonValueKind.Number || !trimColorValue.TryGetInt32(out var colorIndex) ||
                colorIndex is < 0 or > (int)RoofTrimColor.White)
                throw new ArgumentException("Unknown roof trim colour");
            planChanged |= plan.SetTrimColor((RoofTrimColor)colorIndex);
        }
        var erased = 0;
        var charge = 0;
        string? refusal = null;
        var selectionBefore = roofSelection;
        if (request.TryGetProperty("bake", out var bakeValue) && bakeValue.ValueKind == JsonValueKind.True)
        {
            var generated = Enumerable.Range(1, Stories)
                .SelectMany(level => RoofFootprint.AutoRoofs(currentLot, level, current.WalkOrder, AutoRoofStyle.Gable))
                .Select(piece => piece with { Pitch = roof.Pitch })
                .ToArray();
            var autoChanged = plan.SetAuto(AutoRoofStyle.None);
            planChanged |= autoChanged | plan.Bake(generated) > 0;
            roofSelection = null;
        }
        if (request.TryGetProperty("pick", out var pickValue))
            roofSelection = pickValue.ValueKind == JsonValueKind.Array ? PickRoof(currentLot, plan, pickValue, roof.Pitch) : null;
        if (request.TryGetProperty("edit", out var editValue) && editValue.ValueKind == JsonValueKind.Object)
        {
            if (roofSelection is not { } chosen || plan.Find(chosen) is not { } old)
                throw new InvalidOperationException("Select a roof first");
            if (editValue.TryGetProperty("delete", out var deleteValue) && deleteValue.ValueKind == JsonValueKind.True)
            {
                charge -= DormerWindowPrice(old.Window);
                planChanged |= plan.Remove(old);
                erased = 1;
                roofSelection = null;
            }
            else
            {
                var updated = old;
                if (editValue.TryGetProperty("pitch", out var piecePitch))
                {
                    if (piecePitch.ValueKind != JsonValueKind.Number || !piecePitch.TryGetSingle(out var value) || !float.IsFinite(value))
                        throw new ArgumentException("Roof pitch must be a finite number");
                    if (old.Shape == RoofShape.Dormer) refusal = "Dormers follow the pitch of the roof they sit on.";
                    else updated = updated with { Pitch = Math.Clamp(value, 0f, LotRoof.MaxPitch) };
                }
                if (editValue.TryGetProperty("turn", out var turnValue))
                {
                    if (turnValue.ValueKind != JsonValueKind.Number || !turnValue.TryGetInt32(out var steps))
                        throw new ArgumentException("Roof turn must be a whole number");
                    var count = DrawnRoof.FacingCount(old.Shape);
                    if (old.Shape != RoofShape.Dormer) updated = updated with { Facing = ((updated.Facing + steps) % count + count) % count };
                }
                if (editValue.TryGetProperty("edge", out var edgeValue))
                {
                    if (edgeValue.ValueKind != JsonValueKind.Number || !edgeValue.TryGetInt32(out var edgeIndex) ||
                        edgeIndex is < 0 or > (int)RoofEdge.White)
                        throw new ArgumentException("Unknown roof trim");
                    updated = updated with { Edge = (RoofEdge)edgeIndex };
                }
                planChanged |= plan.Replace(old, updated);
                roofSelection = updated;
            }
        }
        if (request.TryGetProperty("erase", out var eraseValue) && eraseValue.ValueKind == JsonValueKind.Object)
        {
            var area = ReadRoofRectangle(eraseValue, RoofShape.Gable);
            charge -= plan.Overlapping(area.Level, area.X, area.Y, area.Width, area.Depth).Sum(gone => DormerWindowPrice(gone.Window));
            erased = plan.Erase(area.Level, area.X, area.Y, area.Width, area.Depth);
            planChanged |= erased > 0;
        }
        if (request.TryGetProperty("draw", out var drawValue) && drawValue.ValueKind == JsonValueKind.Object)
        {
            var drawn = ReadRoofRectangle(drawValue, null);
            if (drawn.Shape != RoofShape.Dormer)
            {
                refusal = RoofSupportRefusal(currentLot, drawn);
                if (refusal is null) planChanged |= plan.Add(drawn with { Pitch = roof.Pitch });
            }
            else
            {
                var placed = PlaceDormer(currentLot, plan, drawn, ReadDormerWindow(drawValue), roof.Pitch);
                refusal = placed.Refusal;
                if (placed.Roof is { } dormer)
                {
                    var cost = DormerWindowPrice(dormer.Window) - (placed.Replaced is { } old ? DormerWindowPrice(old.Window) : 0);
                    if (cost > 0 && cost > budget.ReadFamilyBudget()) refusal = "You can't afford that window.";
                    else
                    {
                        var added = placed.Replaced is { } replaced ? plan.Replace(replaced, dormer) : plan.Add(dormer);
                        if (added) charge += cost;
                        planChanged |= added;
                    }
                }
            }
        }
        var previewChanged = false;
        if (request.TryGetProperty("preview", out var previewValue))
        {
            var previous = roofPreview;
            if (previewValue.ValueKind == JsonValueKind.Object)
            {
                var previewPlan = LotRoofPlan.Read(currentLot);
                var erasing = previewValue.TryGetProperty("erase", out var eraseFlag) && eraseFlag.ValueKind == JsonValueKind.True;
                var ghost = ReadRoofRectangle(previewValue, erasing ? RoofShape.Gable : null);
                var placed = !erasing && ghost.Shape == RoofShape.Dormer
                    ? PlaceDormer(currentLot, previewPlan, ghost, ReadDormerWindow(previewValue), roof.Pitch)
                    : default;
                refusal = erasing ? null : ghost.Shape == RoofShape.Dormer ? placed.Refusal : RoofSupportRefusal(currentLot, ghost);
                var doomed = erasing ? previewPlan.Overlapping(ghost.Level, ghost.X, ghost.Y, ghost.Width, ghost.Depth).ToArray() : [];
                var hovering = previewValue.TryGetProperty("hover", out var hoverFlag) && hoverFlag.ValueKind == JsonValueKind.True;
                var refused = !erasing && !hovering && refusal is not null;
                if (erasing ? doomed.Length == 0 : (ghost.Shape == RoofShape.Dormer && placed.Roof is null) || (hovering && roofSelection is not null))
                {
                    roofPreview = null;
                    previewChanged = previous is not null;
                }
                else
                {
                    if (placed is { Roof: { } dormer, Replaced: { } replaced }) previewPlan.Replace(replaced, ghost = dormer);
                    else if (placed.Roof is { } fresh) previewPlan.Add(ghost = fresh);
                    else if (!erasing) previewPlan.Add(ghost = ghost with { Pitch = roof.Pitch });
                    var previewLot = erasing ? LotRoofPlan.WithErasing(currentLot, doomed)
                        : LotRoofPlan.WithGhost(previewPlan.WriteTo(currentLot), ghost);
                    if (refused) previewLot = LotRoofPlan.WithErasing(previewLot, [ghost]);
                    var key = (erasing ? ghost with { Facing = -1 } : ghost, roof.Pitch, roof.Style, refused);
                    previewChanged = previous is not { } old || !ReferenceEquals(old.Base, currentLot) || old.Key != key;
                    if (previewChanged) roofPreview = (currentLot, previewLot, key);
                }
            }
            else
            {
                roofPreview = null;
                previewChanged = previous is not null;
            }
        }
        if (changed || planChanged)
        {
            var updated = planChanged ? plan.WriteTo(currentLot) : currentLot;
            if (changed) updated = roof.WriteTo(updated);
            if (charge != 0) budget.AlterFamilyBudget(WallpaperTool.ExpenseCategory, charge);
            undoStack.Push(new ArchitectureEdit(currentLot, updated, charge));
            redoStack.Clear();
            lot = updated;
            lotValuationEdited = true;
            roofPreview = null;
        }
        previewChanged |= roofSelection != selectionBefore;
        var styleIndex = styles.ToList().FindIndex(style => string.Equals(style, roof.Style, StringComparison.OrdinalIgnoreCase));
        return new
        {
            applied = true,
            changed = changed || planChanged,
            previewChanged,
            roofSelected = SelectedRoofState(),
            erased,
            roofStyle = roof.Style,
            roofStyleIndex = styleIndex >= 0 ? styleIndex : 0,
            roofPitch = roof.Pitch,
            roofAuto = (int)plan.Shown,
            roofTrim = (int)plan.Trim,
            roofTrimColor = (int)plan.TrimColor,
            refusal,
            charge,
            budget = budget.ReadFamilyBudget(),
            canUndo = undoStack.Count > 0,
            canRedo = redoStack.Count > 0,
        };
    }

    private (IffFile Base, IffFile Lot, (DrawnRoof Roof, float Pitch, string Style, bool Refused) Key)? roofPreview;
    private DrawnRoof? roofSelection;
    private (IffFile Base, DrawnRoof Roof, IffFile Lot)? roofSelectionLot;

    private DrawnRoof? SelectedRoof => roofSelection is { } chosen && lot is { } current ? LotRoofPlan.Read(current).Find(chosen) : null;

    private object? SelectedRoofState() => SelectedRoof is { } chosen && lot is { } current
        ? new
        {
            shape = (int)chosen.Shape,
            pitch = chosen.Pitch ?? LotRoof.Read(current).Pitch,
            edge = chosen.Edge is { } edge ? (int?)edge : null,
        }
        : null;

    private IffFile? SelectionLot(IffFile current)
    {
        if (SelectedRoof is not { } chosen) return null;
        if (roofSelectionLot is { } cached && ReferenceEquals(cached.Base, current) && cached.Roof == chosen) return cached.Lot;
        var marked = LotRoofPlan.WithSelection(current, chosen);
        roofSelectionLot = (current, chosen, marked);
        return marked;
    }

    private DrawnRoof? PickRoof(IffFile currentLot, LotRoofPlan plan, JsonElement samples, float lotPitch)
    {
        const float StoryHeight = 2.95f;
        var count = 0;
        foreach (var sample in samples.EnumerateArray())
        {
            if (++count > 256) break;
            if (sample.ValueKind != JsonValueKind.Array || sample.GetArrayLength() != 3) throw new ArgumentException("Roof pick sample is invalid");
            var x = sample[0].GetInt32();
            var y = sample[1].GetInt32();
            var altitude = sample[2].GetSingle();
            DrawnRoof? best = null;
            var bestTop = float.NegativeInfinity;
            for (var level = Stories; level >= 1; level--)
            {
                var floor = level * StoryHeight;
                if (floor > altitude + 0.05f || RoofCoverage(currentLot, level) is not { } coverage) continue;
                foreach (var candidate in plan.OnLevel(level))
                {
                    if (coverage.SurfaceHeight(candidate, x + 0.5f, y + 0.5f, lotPitch) is not { } height) continue;
                    var top = floor + height;
                    if (top >= altitude - 0.2f && top > bestTop) (best, bestTop) = (candidate, top);
                }
                if (best is not null) return best;
            }
        }
        return null;
    }
    private (IffFile Lot, Dictionary<int, LotRoofCoverage> Levels)? roofCoverage;

    private readonly Dictionary<uint, (int Width, int Height)?> dormerWindowSizes = [];

    private LotRoofCoverage? RoofCoverage(IffFile currentLot, int level)
    {
        if (roofCoverage is not { } cached || !ReferenceEquals(cached.Lot, currentLot))
            roofCoverage = cached = (currentLot, LotRoofCoverage.Build(currentLot, Stories, world?.WalkOrder ?? []));
        return cached.Levels.GetValueOrDefault(level);
    }

    private (DrawnRoof? Roof, DrawnRoof? Replaced, string? Refusal) PlaceDormer(IffFile currentLot, LotRoofPlan plan, DrawnRoof target,
        uint window, float pitch)
    {
        var coverage = RoofCoverage(currentLot, target.Level);
        var existing = window != 0 ? plan.DormerAt(target.Level, target.X, target.Y) : null;
        if ((existing ?? coverage?.PlaceDormer(target.Level, target.X, target.Y, pitch)) is not { } dormer || coverage is null)
            return (null, null, null);
        dormer = dormer with { Pitch = dormer.Pitch ?? pitch };
        if (window == 0) return (dormer, null, null);
        if (existing is { } same && same.Window == window) return (null, null, null);
        if (DormerWindowSize(window) is not { } size)
            return (null, null, "Only windows can go in a dormer.");
        if (coverage.DormerRiseForWindow(dormer, pitch, size.Width, size.Height) is not { } rise)
            return (null, null, size.Width > RoofShapeMesh.WallPixelsPerTile + RoofShapeMesh.WindowOverhangPixels * 2
                ? "That window is too wide for a dormer."
                : "That window is too tall for a dormer on this roof.");
        return (dormer with { Window = window, Rise = rise }, existing, null);
    }

    private static uint ReadDormerWindow(JsonElement value) =>
        value.TryGetProperty("window", out var field) && field.ValueKind == JsonValueKind.Number && field.TryGetUInt32(out var guid) ? guid : 0;

    private ObjectCatalogEntry? DormerWindowEntry(uint guid) =>
        guid != 0 && registry?.Find(guid) is { } entry &&
        ObjectCatalog.TryGetEntry(entry, language, CurrentCatalogLotType(), out var item) && item is not null &&
        (item.Categories & (1 << OriginalWindowCategory)) != 0
            ? item
            : null;

    private const int OriginalWindowCategory = 9;

    private int DormerWindowPrice(uint guid) => DormerWindowEntry(guid)?.Price ?? 0;

    private (int Width, int Height)? DormerWindowSize(uint guid)
    {
        if (dormerWindowSizes.TryGetValue(guid, out var cached)) return cached;
        (int Width, int Height)? size = null;
        if (DormerWindowEntry(guid) is { } item && ObjectCatalog.RenderWallObject(item.Source) is { } art &&
            SceneExporter.FlattenWallObject(art.Canvas, art.Width, art.Height) is { } flat)
            size = (flat.Width, flat.Height);
        return dormerWindowSizes[guid] = size;
    }

    private const int RoofOverhang = 1;

    private static string? RoofSupportRefusal(IffFile lot, DrawnRoof roof)
    {
        if (!LotWalls.HasStoredArray(lot, roof.Level)) return "Roofs need walls underneath to hold them up.";
        var walls = LotWalls.Read(lot, roof.Level);
        var rooms = RoomMap.Build(lot, roof.Level, LotWalls.Size, LotWalls.Size);
        bool Enclosed(ushort room) => room != RoomMap.NoRoom && !rooms.IsOutside(room);
        var supported = 0;
        var indoors = new List<(int X, int Y)>();
        var walled = new List<(int X, int Y)>();
        for (var y = roof.Y; y < roof.Bottom; y++)
        for (var x = roof.X; x < roof.Right; x++)
        {
            var inside = Enclosed(rooms.RoomAt(x, y)) ||
                rooms.AdjacentRoomsAtTile(x, y) is { } pair && (Enclosed(pair.First) || Enclosed(pair.Second));
            if (inside) indoors.Add((x, y));
            else if (walls[x, y][0] != 0) walled.Add((x, y));
            else continue;
            supported++;
        }
        if (supported * 2 < roof.Width * roof.Depth) return "Roofs need walls underneath to hold them up.";
        var held = indoors.Count > 0 ? indoors : walled;
        return roof.X < held.Min(tile => tile.X) - RoofOverhang || roof.Y < held.Min(tile => tile.Y) - RoofOverhang ||
               roof.Right - 1 > held.Max(tile => tile.X) + RoofOverhang || roof.Bottom - 1 > held.Max(tile => tile.Y) + RoofOverhang
            ? "Roofs can't reach this far past the walls."
            : null;
    }

    private DrawnRoof ReadRoofRectangle(JsonElement value, RoofShape? fixedShape)
    {
        int Field(string name)
        {
            if (!value.TryGetProperty(name, out var field) || field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out var number))
                throw new ArgumentException($"Roof rectangle needs a whole-number {name}");
            return number;
        }
        int OptionalField(string name, int fallback) =>
            value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number && field.TryGetInt32(out var number) ? number : fallback;
        int x = Field("x"), y = Field("y"), width = Field("width"), depth = Field("depth"), level = Field("level");
        var shapeIndex = fixedShape is { } fixedValue ? (int)fixedValue : Field("shape");
        if (shapeIndex is < 0 or > (int)RoofShape.Dormer) throw new ArgumentException("Unknown roof shape");
        var shape = (RoofShape)shapeIndex;
        var facing = OptionalField("facing", DrawnRoof.DefaultFacing(shape, width, depth));
        if (facing < 0 || facing >= DrawnRoof.FacingCount(shape)) throw new ArgumentException("Roof facing is out of range");
        if (!LevelExists(level, Stories)) throw new ArgumentException("Roofs must sit on a built story");
        if (width < 1 || depth < 1 || x < 1 || y < 1 || x + width > LotWidth - 1 || y + depth > LotWidth - 1)
            throw new ArgumentException("Roofs must stay inside the lot");
        return new DrawnRoof(level, x, y, width, depth, shape, facing);
    }

    private object ArchitectureHistory(bool undo)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing architecture");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Architecture editing requires an active household");
        var source = undo ? undoStack : redoStack;
        if (source.Count == 0) return new { applied = false, command = undo ? "UNDO" : "REDO", canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        var edit = source.Peek();
        var charge = undo ? -edit.Charge : edit.Charge;
        if (charge > 0 && charge > budget.ReadFamilyBudget())
            return new { applied = false, command = undo ? "UNDO" : "REDO", insufficientFunds = true, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        switch (edit)
        {
            case ArchitectureEdit arch:
                if (!undo && arch.DemolishedOpenings is { Count: > 0 } redoDemolish)
                {
                    foreach (var rec in redoDemolish)
                    {
                        if (current.ObjectById(rec.Token.CurrentId) is { } portal)
                        {
                            current.DemolishObject(portal, runCleanup: true);
                            liveTokens.Remove(rec.Token.CurrentId);
                        }
                    }
                }
                lot = undo ? arch.Before : arch.After;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
                if (undo && arch.DemolishedOpenings is { Count: > 0 } undoRestore)
                {
                    foreach (var rec in undoRestore)
                    {
                        ApplyPortalWallEdits(rec.ResetWallEdits);
                        var created = CreateAndPlaceBuildObject(current, rec.Guid, rec.Position, rec.DirectionFlag, null);
                        var lead = MultiTileMembers(current, created).FirstOrDefault() ?? created;
                        lead[ObjectData.CurrentValue] = rec.SavedCurrentValue;
                        rec.Token.CurrentId = lead.Id;
                        liveTokens[lead.Id] = rec.Token;
                    }
                    lot = arch.Before;
                    RefreshWorldRoomMaps(current, lot);
                }
                if (arch.DemolishedOpenings is { Count: > 0 })
                    FlushPendingLotUpdates(current);
                if (charge != 0) budget.AlterFamilyBudget(7, charge);
                break;
            case RecolourEdit paint:
            {
                var item = current.ObjectById(paint.Token.CurrentId) ?? throw new InvalidOperationException("Object is no longer on the lot");
                foreach (var member in MultiTileMembers(current, item))
                    member.Recolour = undo ? paint.Before : paint.After;
                break;
            }
            case BuildObjectEdit change:
            {
                var targetLot = undo ? change.LotBefore : change.LotAfter;
                bool sold = change.SoldState is not null;
                if (undo == sold)
                {
                    var created = CreateAndPlaceBuildObject(current, change.Guid, change.Position, change.DirectionFlag, targetLot);
                    var members = MultiTileMembers(current, created);
                    foreach (var member in members) member.Recolour = change.Colour;
                    if (change.SoldState is { } state)
                    {
                        foreach (var (member, values) in members.Zip(state))
                            for (int i = 0; i < SoldObjectFields.Length; i++)
                                member[SoldObjectFields[i]] = values[i];
                    }
                    change.Token.CurrentId = members[0].Id;
                    liveTokens[change.Token.CurrentId] = change.Token;
                }
                else
                {
                    var item = current.ObjectById(change.Token.CurrentId) ?? throw new InvalidOperationException("Object is no longer on the lot");
                    var members = MultiTileMembers(current, item);
                    current.DemolishObject(item, runCleanup: true);
                    foreach (var member in members) audio?.RemoveOwner(member.Id);
                    liveTokens.Remove(change.Token.CurrentId);
                }
                if (targetLot is not null && !ReferenceEquals(lot, targetLot))
                {
                    lot = targetLot;
                    RefreshWorldRoomMaps(current, lot);
                }
                lotValuationEdited = true;
                if (charge != 0) budget.AlterFamilyBudget(change.ExpenseType, charge);
                FlushPendingLotUpdates(current);
                break;
            }
            case BuildMoveEdit move:
            {
                var item = current.ObjectById(move.Token.CurrentId) ?? throw new InvalidOperationException("Build-mode object is no longer on the lot");
                var targetPos = undo ? move.OldPosition : move.NewPosition;
                var targetDir = undo ? move.OldDirectionFlag : move.NewDirectionFlag;
                var targetLot = undo ? move.LotBefore : move.LotAfter;
                if (!current.MoveObjectFromEditor(item, targetPos, targetDir, TreeRunner.CreateTransientStack(current, item)))
                    throw new InvalidOperationException("Object cannot be placed at that position");
                if (targetLot is not null && !ReferenceEquals(lot, targetLot))
                {
                    lot = targetLot;
                    RefreshWorldRoomMaps(current, lot);
                }
                lotValuationEdited = true;
                FlushPendingLotUpdates(current);
                break;
            }
        }
        source.Pop();
        (undo ? redoStack : undoStack).Push(edit);
        return new { applied = true, command = undo ? "UNDO" : "REDO", charge, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
    }

    private object ArchitectureBatch(JsonElement request, out int changed)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        var currentLot = lot ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing architecture");
        if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active game dialog before editing architecture");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Architecture editing requires an active household");
        if (!request.TryGetProperty("commands", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > 4096)
            throw new ArgumentException("commands must be an array of at most 4096 entries");
        var catalog = floorCatalog ??= FloorCatalog.Open(game, language);
        var price = catalog.TerrainPrice();
        var terrain = LotTerrain.Read(currentLot);
        var grass = LotGrass.Read(currentLot);
        var lotTiles = EffectiveLotTiles(currentLot, current);
        TerrainTool CreateTool()
        {
            var stories = LotTiles.BuiltStories(currentLot, current.WalkOrder);
            var floors = Enumerable.Range(1, stories).Select(lvl => LotFloors.Read(currentLot, lvl)).ToArray();
            var walls = Enumerable.Range(1, stories).Select(lvl => LotWalls.Read(currentLot, lvl)).ToArray();
            return new TerrainTool(current, terrain, budget, price, lotTiles, LotPool.Read(currentLot),
                floors, walls, LotWater.Read(currentLot));
        }
        TerrainTool? tool = null;
        changed = 0;
        var grassChanged = 0;
        var refused = false;
        var grassCost = 0;
        var insufficient = false;
        foreach (var item in list.EnumerateArray())
        {
            int Number(string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed)
                ? parsed : throw new ArgumentException($"{name} must be an integer");
            var command = item.TryGetProperty("command", out var commandValue) ? commandValue.GetString() : null;
            switch (command)
            {
                case "TERRAIN_RAISE":
                {
                    tool ??= CreateTool();
                    var smooth = item.TryGetProperty("pattern", out var patEl) && patEl.ValueKind == JsonValueKind.Number && patEl.TryGetInt32(out var patVal) && patVal != 0;
                    if (smooth)
                    {
                        var tx = Number("x");
                        var ty = Number("y");
                        var targetHeight = Math.Clamp((short)Number("style"), (short)0, (short)TerrainTool.MaximumHeight);
                        var currentHeight = (uint)tx < LotWalls.Size && (uint)ty < LotWalls.Size ? terrain.Height(tx, ty) : (byte)0;
                        var stepDelta = Math.Sign(targetHeight - currentHeight);
                        if (stepDelta == 0) break;
                        changed += tool.SmoothRaise(tx, ty, stepDelta);
                    }
                    else
                    {
                        changed += tool.Raise(Number("x"), Number("y"), (short)Number("style"));
                    }
                    break;
                }
                case "TERRAIN_FLATTEN":
                    tool ??= CreateTool();
                    changed += tool.Level(Number("x"), Number("y"), Number("x") + Number("x2") + 1, Number("y") + Number("y2") + 1, (short)Number("style"));
                    break;
                case "GRASS_DOT":
                {
                    var x = Number("x");
                    var y = Number("y");
                    var delta = (short)Number("pattern");
                    if (!terrain.EditableTile(x, y)) throw new ArgumentException("Grass tile is outside the lot");
                    if (!lotTiles.InsideLot(x, y)) break;
                    var state = grass[x, y];
                    var next = Math.Clamp(state + delta, 0, 255);
                    var cost = (Math.Abs(next - state) + 63) / 64 * price;
                    if (next != state && (tool?.Pending ?? 0) + grassCost + cost <= budget.ReadFamilyBudget())
                    {
                        grass[x, y] = next;
                        grassCost += cost;
                        grassChanged++;
                        changed++;
                    }
                    else if (next != state) insufficient = true;
                    break;
                }
                default:
                    throw new NotSupportedException($"Native terrain command '{command}' is not implemented");
            }
            insufficient |= tool?.InsufficientFunds == true;
            refused |= tool?.Refused == true;
        }
        var strokeId = request.TryGetProperty("strokeId", out var strokeValue) &&
            strokeValue.ValueKind == JsonValueKind.String &&
            strokeValue.GetString() is { Length: > 0 } parsedStroke
            ? parsedStroke : null;
        var charge = (tool?.Pending ?? 0) + grassCost;
        if (changed > 0)
        {
            tool?.Commit();
            if (grassCost > 0) budget.AlterFamilyBudget(TerrainTool.ExpenseCategory, grassCost);
            var updated = changed > grassChanged ? terrain.WriteTo(currentLot) : currentLot;
            if (grassChanged > 0) updated = grass.WriteTo(updated);
            if (strokeId is not null &&
                undoStack.TryPeek(out var topEntry) &&
                topEntry is ArchitectureEdit prev &&
                string.Equals(prev.StrokeId, strokeId, StringComparison.Ordinal))
            {
                undoStack.Pop();
                undoStack.Push(new ArchitectureEdit(prev.Before, updated, prev.Charge + charge, strokeId));
            }
            else
            {
                undoStack.Push(new ArchitectureEdit(currentLot, updated, charge, strokeId));
            }
            redoStack.Clear();
            lot = updated;
            lotValuationEdited = true;
            buildableLot = updated;
            if (changed > grassChanged) current.LotTerrain = terrain;
        }
        return new { applied = true, changed, charge = changed > 0 ? charge : 0, insufficientFunds = insufficient, refused, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
    }

    private object ArchitectureCommand(JsonElement request)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        var currentLot = lot ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing architecture");
        if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active game dialog before editing architecture");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Architecture editing requires an active household");
        var command = request.TryGetProperty("command", out var commandValue) ? commandValue.GetString() : null;
        if (command is "TERRAIN_RAISE" or "TERRAIN_FLATTEN" or "GRASS_DOT")
        {
            using var batchDoc = JsonSerializer.SerializeToDocument(new { commands = new[] { request } });
            return ArchitectureBatch(batchDoc.RootElement, out _);
        }
        if (command is not ("FLOOR_RECT" or "FLOOR_FILL" or "FLOOR_FILL_ERASE" or "POOL_RECT" or "POOL_ERASE" or "WATER_RECT" or "WATER_ERASE" or "WALL_LINE" or "WALL_RECT" or "WALL_ERASE" or "WALL_STROKE" or "PATTERN_DOT" or "PATTERN_ERASE" or "PATTERN_FILL" or "PATTERN_FILL_ERASE" or "FOUNDATION_RECT" or "FOUNDATION_ERASE" or "FOUNDATION_STEPS" or "FOUNDATION_STEPS_ERASE" or "FOUNDATION_HOUSE" or "FOUNDATION_HOUSE_ERASE" or "FOUNDATION_PAINT" or "FOUNDATION_PAINT_ERASE" or "BASEMENT_RECT" or "BASEMENT_ERASE")) throw new NotSupportedException($"Native architecture command '{command}' is not implemented");
        int Number(string name) => request.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed)
            ? parsed : throw new ArgumentException($"{name} must be an integer");
        bool IsWaterBuildModeObject(int guid)
        {
            if (registry?.Find(unchecked((uint)guid)) is not { } objectEntry) return false;
            if (objectEntry.Definition[ObjdField.RoomSort] != 0) return false;
            if (objectEntry.Definition[ObjdField.BuildModeType] == 7) return true;
            var masterId = objectEntry.Definition[ObjdField.MasterId];
            if (masterId == 0) return false;
            if (registry.FindAlternativeType(objectEntry) is { } alt && alt.Definition[ObjdField.RoomSort] == 0 && alt.Definition[ObjdField.BuildModeType] == 7) return true;
            return objectEntry.File.OfType(ResourceType.Objd)
                .Select(chunk => Objd.Read(objectEntry.File, chunk))
                .Any(def => def[ObjdField.MasterId] == masterId && def[ObjdField.SubIndex] == ushort.MaxValue && def[ObjdField.RoomSort] == 0 && def[ObjdField.BuildModeType] == 7);
        }
        var isFloorPond = command == "FLOOR_RECT" && request.TryGetProperty("pattern", out var floorPatternProp)
            && floorPatternProp.ValueKind == JsonValueKind.Number && floorPatternProp.TryGetInt32(out var floorPatternVal) && floorPatternVal == 65534;
        if (command is "WATER_RECT" or "WATER_ERASE" || isFloorPond)
        {
            var waterLevel = Number("level");
            if (waterLevel != 1) throw new ArgumentException("Water can only be edited on the ground floor");
            var waterCatalog = floorCatalog ??= FloorCatalog.Open(game, language);
            var waterFloors = LotFloors.Read(currentLot, 1);
            var waterLayer = LotWater.Read(currentLot);
            var waterPools = LotPool.Read(currentLot);
            var waterTiles = LotTiles.Read(currentLot);
            var waterTool = new WaterTool(current, waterLayer, waterFloors, waterPools, waterTiles, LotTerrain.Read(currentLot),
                LotWalls.Read(currentLot, 1), waterCatalog, budget, IsWaterBuildModeObject);
            var waterX = Number("x");
            var waterY = Number("y");
            var waterDeltaX = Number("x2");
            var waterDeltaY = Number("y2");
            if (Math.Abs((long)waterDeltaX) > 128 || Math.Abs((long)waterDeltaY) > 128)
                throw new ArgumentException("Water rectangle extent is outside the lot");
            var waterErase = command == "WATER_ERASE";
            var waterResult = waterTool.Rectangle(waterX, waterY, checked(waterX + waterDeltaX), checked(waterY + waterDeltaY), waterErase);
            if (waterResult.Applied)
            {
                var updated = waterLayer.WriteTo(waterFloors.WriteTo(currentLot));
                undoStack.Push(new ArchitectureEdit(currentLot, updated, waterResult.Charge));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = waterResult.Applied, command, changed = waterResult.Changed, charge = waterResult.Charge, insufficientFunds = waterResult.InsufficientFunds, refused = waterResult.Refused, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        if (command is "POOL_RECT" or "POOL_ERASE")
        {
            var poolLevel = Number("level");
            if (poolLevel != 1) throw new ArgumentException("Pools can only be edited on the ground floor");
            var poolCatalog = floorCatalog ??= FloorCatalog.Open(game, language);
            if (!poolCatalog.Contains(65535)) throw new InvalidDataException("Build.iff has no pool price");
            var poolFloors = LotFloors.Read(currentLot, 1);
            var poolLayer = LotPool.Read(currentLot);
            var poolTiles = EffectiveLotTiles(currentLot, current);
            var poolTool = new PoolTool(current, poolFloors, poolLayer, poolTiles, LotTerrain.Read(currentLot), LotWalls.Read(currentLot, 1), poolCatalog, budget,
                IsWaterBuildModeObject, LotWater.Read(currentLot));
            var poolX = Number("x");
            var poolY = Number("y");
            var poolDeltaX = Number("x2");
            var poolDeltaY = Number("y2");
            if (Math.Abs((long)poolDeltaX) > 128 || Math.Abs((long)poolDeltaY) > 128)
                throw new ArgumentException("Pool rectangle extent is outside the lot");
            var poolResult = poolTool.Rectangle(poolX, poolY, checked(poolX + poolDeltaX), checked(poolY + poolDeltaY), command == "POOL_ERASE");
            if (poolResult.Applied)
            {
                var updated = poolLayer.WriteTo(poolFloors.WriteTo(currentLot));
                undoStack.Push(new ArchitectureEdit(currentLot, updated, poolResult.Charge));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = poolResult.Applied, command, changed = poolResult.Changed, charge = poolResult.Charge, insufficientFunds = poolResult.InsufficientFunds, refused = poolResult.Refused, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        if (command is "FOUNDATION_RECT" or "FOUNDATION_ERASE" or "FOUNDATION_STEPS" or "FOUNDATION_STEPS_ERASE" or "FOUNDATION_HOUSE" or "FOUNDATION_HOUSE_ERASE" or "FOUNDATION_PAINT" or "FOUNDATION_PAINT_ERASE")
        {
            if (Number("level") != 1) throw new ArgumentException("Foundations can only be built on the ground floor");
            var foundationX = Number("x");
            var foundationY = Number("y");
            var foundationDeltaX = Number("x2");
            var foundationDeltaY = Number("y2");
            if (Math.Abs((long)foundationDeltaX) > 128 || Math.Abs((long)foundationDeltaY) > 128)
                throw new ArgumentException("Foundation rectangle extent is outside the lot");
            var foundationHeight = request.TryGetProperty("height", out _) ? Number("height") : LotFoundation.DefaultUnits;
            if (!LotFoundation.HeightChoices.Contains(foundationHeight)) throw new ArgumentException("Unsupported foundation height");
            var paintErase = command == "FOUNDATION_PAINT_ERASE";
            var paintSide = request.TryGetProperty("side", out _) ? Number("side") : -1;
            var foundationPattern = paintErase ? LotFoundation.DefaultPattern
                : request.TryGetProperty("pattern", out _) ? Number("pattern") : LotFoundation.DefaultPattern;
            if (foundationPattern is <= 0 or >= 65534) throw new ArgumentException("Unsupported foundation pattern");
            var foundationWallpapers = wallpaperCatalogCache ??= WallpaperCatalog.Open(game, language);
            var foundationBasePrice = foundationPattern >= 256 ? foundationWallpapers.Price(foundationPattern) : 0;
            var (effectiveFoundationPattern, updatedFoundationWallMap) = ResolveDynamicLotMaterial(
                currentLot,
                ResourceType.Parse("WALm"),
                foundationPattern,
                WallpaperCatalog.DynamicEntries(game),
                id => foundationWallpapers.SetDynamicPrice(id, foundationBasePrice));
            var foundationLayer = LotFoundation.Read(currentLot);
            var foundationTerrain = LotTerrain.Read(currentLot);
            var foundationLotTiles = EffectiveLotTiles(currentLot, current);
            var foundationStories = LotTiles.BuiltStories(currentLot, current.WalkOrder);
            IFamilyBudget foundationFunds = foundationQuoteOnly ? new QuotingFamilyBudget(budget) : budget;
            var leveller = new TerrainTool(current, foundationTerrain, foundationFunds, (floorCatalog ??= FloorCatalog.Open(game, language)).TerrainPrice(),
                foundationLotTiles, LotPool.Read(currentLot),
                Enumerable.Range(1, foundationStories).Select(lvl => LotFloors.Read(currentLot, lvl)).ToArray(),
                Enumerable.Range(1, foundationStories).Select(lvl => LotWalls.Read(currentLot, lvl)).ToArray(),
                LotWater.Read(currentLot));
            var foundationTool = new FoundationTool(current, foundationLayer, foundationLotTiles, foundationTerrain,
                LotWalls.Read(currentLot, 1), LotPool.Read(currentLot), LotWater.Read(currentLot), foundationFunds, leveller);
            var toX = checked(foundationX + foundationDeltaX);
            var toY = checked(foundationY + foundationDeltaY);
            var foundationResult = command switch
            {
                "FOUNDATION_RECT" or "FOUNDATION_ERASE" => foundationTool.Rectangle(foundationX, foundationY, toX, toY, command == "FOUNDATION_ERASE",
                    foundationHeight, (ushort)effectiveFoundationPattern),
                "FOUNDATION_HOUSE" or "FOUNDATION_HOUSE_ERASE" => foundationTool.House(foundationX, foundationY, command == "FOUNDATION_HOUSE_ERASE",
                    foundationHeight, (ushort)effectiveFoundationPattern),
                "FOUNDATION_PAINT" or "FOUNDATION_PAINT_ERASE" => foundationTool.PaintSide(foundationX, foundationY,
                    paintSide, paintErase && paintSide == LotFoundation.TreadsSide ? (ushort)0 : (ushort)effectiveFoundationPattern,
                    request.TryGetProperty("whole", out var wholeValue) && wholeValue.ValueKind == JsonValueKind.True,
                    paintErase ? 0 : foundationWallpapers.Price(effectiveFoundationPattern)),
                _ => foundationTool.Steps(foundationX, foundationY, toX, toY, command == "FOUNDATION_STEPS_ERASE"),
            };
            if (foundationQuoteOnly)
                return new { applied = foundationResult.Applied, command, charge = foundationResult.Charge, refused = foundationResult.Refused, lowers = foundationResult.Lowers };
            if (foundationResult.Applied)
            {
                var updated = foundationTerrain.WriteTo(foundationLayer.WriteTo(currentLot));
                if (updatedFoundationWallMap is not null && !paintErase && command is not ("FOUNDATION_ERASE" or "FOUNDATION_HOUSE_ERASE" or "FOUNDATION_STEPS" or "FOUNDATION_STEPS_ERASE"))
                    updated = SceneExporter.WriteLotMaterialMap(updated, ResourceType.Parse("WALm"), "mLAW", updatedFoundationWallMap);
                undoStack.Push(new ArchitectureEdit(currentLot, updated, foundationResult.Charge));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = foundationResult.Applied, command, changed = foundationResult.Changed, charge = foundationResult.Charge, insufficientFunds = foundationResult.InsufficientFunds, refused = foundationResult.Refused, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        if (command is "BASEMENT_RECT" or "BASEMENT_ERASE")
        {
            var basementX = Number("x");
            var basementY = Number("y");
            var basementDeltaX = Number("x2");
            var basementDeltaY = Number("y2");
            if (Math.Abs((long)basementDeltaX) > 128 || Math.Abs((long)basementDeltaY) > 128)
                throw new ArgumentException("Basement rectangle extent is outside the lot");
            var basementFloors = floorCatalog ??= FloorCatalog.Open(game, language);
            var basementFloor = request.TryGetProperty("pattern", out _) ? Number("pattern") : DefaultBasementFloor(basementFloors);
            if (!basementFloors.Contains(basementFloor) || basementFloor is <= 0 or >= 65534) throw new ArgumentException("Unsupported basement floor pattern");
            IFamilyBudget basementFunds = foundationQuoteOnly ? new QuotingFamilyBudget(budget) : budget;
            var basementTool = new BasementTool(current, currentLot, basementFloors, wallCatalogCache ??= WallCatalog.Open(game, language), basementFunds);
            var basementResult = command == "BASEMENT_RECT"
                ? basementTool.Dig(basementX, basementY, checked(basementX + basementDeltaX), checked(basementY + basementDeltaY), basementFloor)
                : basementTool.Fill(basementX, basementY, checked(basementX + basementDeltaX), checked(basementY + basementDeltaY));
            if (foundationQuoteOnly)
                return new { applied = basementResult.Applied, command, charge = basementResult.Charge, refused = basementResult.Refused, lowers = false };
            if (basementResult is { Applied: true, Lot: { } dugLot })
            {
                var updated = LotTiles.RefreshStructuralFlags(dugLot, current.WalkOrder);
                undoStack.Push(new ArchitectureEdit(currentLot, updated, basementResult.Charge));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = basementResult.Applied, command, changed = basementResult.Changed, charge = basementResult.Charge, insufficientFunds = basementResult.InsufficientFunds, refused = basementResult.Refused, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        if (command is "FLOOR_FILL" or "FLOOR_FILL_ERASE")
        {
            var fillLevel = Number("level");
            if (!LevelExists(fillLevel, BuildableStories)) throw new ArgumentException($"level must be between 1 and {BuildableStories}");
            var fillErase = command == "FLOOR_FILL_ERASE";
            var fillPattern = fillErase ? 0 : Number("pattern");
            var fillCatalog = floorCatalog ??= FloorCatalog.Open(game, language);
            if (fillPattern != 0 && !fillCatalog.Contains(fillPattern)) throw new ArgumentException($"Floor pattern {fillPattern} is not in the build catalog");
            var basePrice = fillPattern is >= 256 and < 65534 ? fillCatalog.Price(fillPattern) : 0;
            var (effectiveFillPattern, updatedFloorMap) = ResolveDynamicLotMaterial(
                currentLot,
                ResourceType.Parse("FLRm"),
                fillPattern,
                FloorCatalog.DynamicEntries(game),
                id => fillCatalog.SetDynamicPrice(id, basePrice));
            var fillFloors = LotFloors.Read(currentLot, fillLevel);
            var fillWalls = LotWalls.Read(currentLot, fillLevel);
            var fillTiles = EffectiveLotTiles(currentLot, current);
            var fillPool = LotPool.Read(currentLot);
            var fillTool = new FloorTool(current, fillFloors, fillCatalog, budget, LotTerrain.Read(currentLot), fillPool, fillTiles, fillWalls, LotWater.Read(currentLot));
            var fillRooms = RoomMap.Build(currentLot, fillLevel, LotWidth, LotHeight);
            var fillHalf = request.TryGetProperty("half", out _) ? Number("half") : 0;
            var filled = fillTool.Fill(fillRooms, Number("x"), Number("y"), effectiveFillPattern, fillHalf);
            var fillInsufficient = fillTool.InsufficientFunds;
            var fillCharge = fillTool.Commit();
            if (filled > 0)
            {
                var updated = fillWalls.WriteTo(fillFloors.WriteTo(currentLot));
                if (updatedFloorMap is not null)
                    updated = SceneExporter.WriteLotMaterialMap(updated, ResourceType.Parse("FLRm"), "mRLF", updatedFloorMap);
                if (fillLevel == 1) updated = fillPool.WriteTo(updated);
                updated = LotTiles.RefreshStructuralFlags(updated, current.WalkOrder);
                undoStack.Push(new ArchitectureEdit(currentLot, updated, fillCharge));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = true, command, changed = filled, charge = fillCharge, insufficientFunds = fillInsufficient, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        if (command is "PATTERN_FILL" or "PATTERN_FILL_ERASE")
        {
            var fillLevel = Number("level");
            if (!LevelExists(fillLevel, BuildableStories)) throw new ArgumentException($"level must be between 1 and {BuildableStories}");
            var fillErase = command == "PATTERN_FILL_ERASE";
            var fillPattern = fillErase ? 0 : Number("pattern");
            var fillCatalog = wallpaperCatalogCache ??= WallpaperCatalog.Open(game, language);
            var baseWallPrice = fillPattern is >= 256 and < 65534 ? fillCatalog.Price(fillPattern) : 0;
            var (effectiveFillPattern, updatedWallMap) = ResolveDynamicLotMaterial(
                currentLot,
                ResourceType.Parse("WALm"),
                fillPattern,
                WallpaperCatalog.DynamicEntries(game),
                id => fillCatalog.SetDynamicPrice(id, baseWallPrice));
            var fillWalls = LotWalls.Read(currentLot, fillLevel);
            var fillTool = new WallpaperTool(fillWalls, fillCatalog, budget, EffectiveLotTiles(currentLot, current));
            var fillRooms = RoomMap.Build(currentLot, fillLevel, LotWidth, LotHeight);
            var filled = fillTool.Fill(fillRooms, Number("x"), Number("y"), effectiveFillPattern, fillErase, request.TryGetProperty("half", out _) ? Number("half") : 0);
            var fillInsufficient = fillTool.InsufficientFunds;
            var fillError = fillTool.Error;
            var fillCharge = fillTool.Commit();
            if (filled > 0)
            {
                var updated = fillWalls.WriteTo(currentLot);
                if (updatedWallMap is not null)
                    updated = SceneExporter.WriteLotMaterialMap(updated, ResourceType.Parse("WALm"), "mLAW", updatedWallMap);
                undoStack.Push(new ArchitectureEdit(currentLot, updated, fillCharge));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = true, command, changed = filled, charge = fillCharge, insufficientFunds = fillInsufficient, error = fillError, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        if (command is "PATTERN_DOT" or "PATTERN_ERASE")
        {
            var dotLevel = Number("level");
            if (!LevelExists(dotLevel, BuildableStories)) throw new ArgumentException($"level must be between 1 and {BuildableStories}");
            var erase = command == "PATTERN_ERASE";
            var dotPattern = erase ? 0 : Number("pattern");
            var patternCatalog = wallpaperCatalogCache ??= WallpaperCatalog.Open(game, language);
            var baseDotPrice = dotPattern is >= 256 and < 65534 ? patternCatalog.Price(dotPattern) : 0;
            var (effectiveDotPattern, updatedDotWallMap) = ResolveDynamicLotMaterial(
                currentLot,
                ResourceType.Parse("WALm"),
                dotPattern,
                WallpaperCatalog.DynamicEntries(game),
                id => patternCatalog.SetDynamicPrice(id, baseDotPrice));
            var patternWalls = LotWalls.Read(currentLot, dotLevel);
            var patternTool = new WallpaperTool(patternWalls, patternCatalog, budget, EffectiveLotTiles(currentLot, current));
            var dotEdge = request.TryGetProperty("edge", out _) ? Number("edge") : (1 << Number("x2"));
            var painted = patternTool.Dot(Number("x"), Number("y"), dotEdge, request.TryGetProperty("side", out _) ? Number("side") : 0, effectiveDotPattern, erase);
            var patternInsufficient = patternTool.InsufficientFunds;
            var patternError = patternTool.Error;
            var patternCharge = patternTool.Commit();
            if (painted)
            {
                var updated = patternWalls.WriteTo(currentLot);
                if (updatedDotWallMap is not null)
                    updated = SceneExporter.WriteLotMaterialMap(updated, ResourceType.Parse("WALm"), "mLAW", updatedDotWallMap);
                undoStack.Push(new ArchitectureEdit(currentLot, updated, patternCharge));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = true, command, changed = painted ? 1 : 0, charge = patternCharge, insufficientFunds = patternInsufficient, error = patternError, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        if (command != "FLOOR_RECT")
        {
            var wallLevel = Number("level");
            if (!LevelExists(wallLevel, BuildableStories)) throw new ArgumentException($"level must be between 1 and {BuildableStories}");
            var wallStyle = request.TryGetProperty("style", out _) ? Number("style") : 1;
            var wallPattern = request.TryGetProperty("pattern", out _) ? Number("pattern") : 0;
            var wallCatalog = wallCatalogCache ??= WallCatalog.Open(game, language);
            var walls = LotWalls.Read(currentLot, wallLevel);
            var wallFloors = LotFloors.Read(currentLot, wallLevel);
            var wallTool = new WallTool(current, walls, LotTerrain.Read(currentLot), wallCatalog, budget, LotPool.Read(currentLot), EffectiveLotTiles(currentLot, current), LotWater.Read(currentLot), wallFloors)
            {
                Foundation = wallLevel == 1 ? LotFoundation.Read(currentLot) : null,
            };
            var beforePortals = current.WalkOrder
                .Where(item => item is not XPerson &&
                               item.Definition[(int)ObjdField.Type] == 8 &&
                               item.Position.Height == wallLevel &&
                               (item.MultiTileMasterId == 0 || item.MultiTileMasterId == item.Id))
                .Select(lead => (
                    Lead: lead,
                    Guid: ResolveCatalogSpawnGuid(lead),
                    Position: lead.Position,
                    DirectionFlag: (byte)(1 << (lead[ObjectData.Direction] & 6)),
                    SavedCurrentValue: lead[ObjectData.CurrentValue],
                    ResetWallEdits: CapturePortalWallEdits(current, lead, resetToDefault: true)))
                .ToArray();
            var segments = 0;
            var wallInsufficient = false;
            if (command == "WALL_STROKE")
            {
                if (!request.TryGetProperty("segments", out var path) || path.ValueKind != JsonValueKind.Array || path.GetArrayLength() > 128)
                    throw new ArgumentException("Wall stroke must contain at most 128 segments");
                foreach (var segment in path.EnumerateArray())
                {
                    if (segment.ValueKind != JsonValueKind.Object || !segment.TryGetProperty("command", out var actionValue))
                        throw new ArgumentException("Wall stroke segment is invalid");
                    var action = actionValue.GetString();
                    if (action is not ("WALL_LINE" or "WALL_RECT" or "WALL_ERASE")) throw new ArgumentException("Wall stroke action is invalid");
                    int SegmentNumber(string name) => segment.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed)
                        ? parsed : throw new ArgumentException($"Wall stroke {name} must be an integer");
                    var segmentStyle = SegmentNumber("style");
                    var segmentPattern = SegmentNumber("pattern");
                    var changedInSegment = action == "WALL_RECT"
                        ? wallTool.Rectangle(SegmentNumber("x"), SegmentNumber("y"), SegmentNumber("x2"), SegmentNumber("y2"), segmentStyle, segmentPattern)
                        : wallTool.Line(SegmentNumber("x"), SegmentNumber("y"), SegmentNumber("x2"), SegmentNumber("y2"), segmentStyle, segmentPattern, action == "WALL_ERASE");
                    segments += changedInSegment;
                    wallInsufficient |= wallTool.InsufficientFunds;
                }
            }
            else
            {
                segments = command == "WALL_RECT"
                    ? wallTool.Rectangle(Number("x"), Number("y"), Number("x2"), Number("y2"), wallStyle, wallPattern)
                    : wallTool.Line(Number("x"), Number("y"), Number("x2"), Number("y2"), wallStyle, wallPattern, command == "WALL_ERASE");
                wallInsufficient = wallTool.InsufficientFunds;
            }
            var wallCharge = wallTool.Commit();
            if (segments > 0)
            {
                List<DemolishedOpeningRecord>? demolishedOpenings = null;
                foreach (var portal in beforePortals)
                {
                    if (current.ObjectById(portal.Lead.Id) is not null) continue;
                    if (!liveTokens.Remove(portal.Lead.Id, out var token))
                        token = new BuildObjectToken(portal.Lead.Id);
                    demolishedOpenings ??= [];
                    demolishedOpenings.Add(new DemolishedOpeningRecord(
                        token, portal.Guid, portal.Position, portal.DirectionFlag, portal.SavedCurrentValue,
                        portal.ResetWallEdits));
                }
                if (demolishedOpenings is { Count: > 0 })
                {
                    FlushPendingLotUpdates(current);
                    foreach (var rec in demolishedOpenings)
                    {
                        foreach (var (editLevel, ownerX, ownerY, bit, style) in rec.ResetWallEdits)
                        {
                            if (editLevel != wallLevel) continue;
                            var cell = walls[ownerX, ownerY];
                            if ((cell[0] & bit) == 0) continue;
                            var styleIndex = bit == 1 ? 2 : 3;
                            if (cell[styleIndex] != style) cell[styleIndex] = style;
                        }
                    }
                }
                var updated = wallFloors.WriteTo(walls.WriteTo(currentLot));
                if (demolishedOpenings is { Count: > 0 })
                {
                    var crossLevelEdits = demolishedOpenings
                        .SelectMany(rec => rec.ResetWallEdits)
                        .Where(edit => edit.Level != wallLevel)
                        .ToArray();
                    if (crossLevelEdits.Length > 0)
                        updated = ApplyPortalWallEditsToLot(updated, crossLevelEdits, out _);
                }
                updated = LotTiles.RefreshStructuralFlags(updated, current.WalkOrder);
                undoStack.Push(new ArchitectureEdit(currentLot, updated, wallCharge, DemolishedOpenings: demolishedOpenings));
                redoStack.Clear();
                lot = updated;
                lotValuationEdited = true;
                RefreshWorldRoomMaps(current, lot);
            }
            return new { applied = true, command, changed = segments, charge = wallCharge, insufficientFunds = wallInsufficient, refused = wallTool.Refused, error = wallTool.Error, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
        }
        var x = Number("x");
        var y = Number("y");
        var level = Number("level");
        var width = Number("x2");
        var depth = Number("y2");
        var pattern = Number("pattern");
        if (!LevelExists(level, BuildableStories)) throw new ArgumentException($"level must be between 1 and {BuildableStories}");
        if (x < 0 || y < 0 || x >= LotWidth || y >= LotHeight) throw new ArgumentException("Architecture command is outside the lot");
        if (Math.Abs((long)width) > 128 || Math.Abs((long)depth) > 128) throw new ArgumentException("Architecture extent is outside the lot");
        var catalog = floorCatalog ??= FloorCatalog.Open(game, language);
        if (pattern != 0 && !catalog.Contains(pattern)) throw new ArgumentException($"Floor pattern {pattern} is not in the build catalog");
        var rectBasePrice = pattern is >= 256 and < 65534 ? catalog.Price(pattern) : 0;
        var (effectiveRectPattern, updatedRectFloorMap) = ResolveDynamicLotMaterial(
            currentLot,
            ResourceType.Parse("FLRm"),
            pattern,
            FloorCatalog.DynamicEntries(game),
            id => catalog.SetDynamicPrice(id, rectBasePrice));
        var floors = LotFloors.Read(currentLot, level);
        var floorWalls = LotWalls.Read(currentLot, level);
        var floorLotTiles = EffectiveLotTiles(currentLot, current);
        var floorPool = LotPool.Read(currentLot);
        var tool = new FloorTool(current, floors, catalog, budget, LotTerrain.Read(currentLot), floorPool, floorLotTiles, floorWalls, LotWater.Read(currentLot));
        var half = request.TryGetProperty("half", out _) ? Number("half") : 0;
        var steps = request.TryGetProperty("treads", out var treads) && treads.ValueKind == JsonValueKind.True
            ? LotFoundation.Read(currentLot) : null;
        var changed = steps is null ? tool.Rectangle(x, y, x + width, y + depth, effectiveRectPattern, half)
            : tool.CoverSteps(steps, x, y, x + width, y + depth, checked((ushort)effectiveRectPattern),
                request.TryGetProperty("whole", out var whole) && whole.ValueKind == JsonValueKind.True);
        var insufficient = tool.InsufficientFunds;
        var charge = tool.Commit();
        if (changed > 0)
        {
            var updated = steps?.WriteTo(currentLot) ?? floorWalls.WriteTo(floors.WriteTo(currentLot));
            if (updatedRectFloorMap is not null)
                updated = SceneExporter.WriteLotMaterialMap(updated, ResourceType.Parse("FLRm"), "mRLF", updatedRectFloorMap);
            if (steps is null && level == 1) updated = floorPool.WriteTo(updated);
            updated = LotTiles.RefreshStructuralFlags(updated, current.WalkOrder);
            undoStack.Push(new ArchitectureEdit(currentLot, updated, charge));
            redoStack.Clear();
            lot = updated;
            lotValuationEdited = true;
            RefreshWorldRoomMaps(current, lot);
        }
        return new { applied = true, command, changed, charge, insufficientFunds = insufficient, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0, budget = budget.ReadFamilyBudget() };
    }

    private object MoveObject(JsonElement request)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing objects");
        if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active game dialog before editing objects");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Object editing requires an active household");
        var id = request.TryGetProperty("objectID", out var idValue) && idValue.TryGetInt16(out var parsedId)
            ? parsedId : throw new ArgumentException("objectID must be a 16-bit object id");
        var x = Coordinate(request, "x");
        var y = Coordinate(request, "y");
        var level = request.TryGetProperty("level", out var levelValue) && levelValue.TryGetInt32(out var parsedLevel)
            ? parsedLevel : throw new ArgumentException("level must be an integer");
        var directionFlag = request.TryGetProperty("direction", out var directionValue) && directionValue.TryGetByte(out var parsedDirection)
            ? parsedDirection : throw new ArgumentException("direction must be 1, 4, 16 or 64");
        if (directionFlag is not (1 or 4 or 16 or 64)) throw new ArgumentException("direction must be 1, 4, 16 or 64");
        if (x < 0 || y < 0 || x >= LotWidth * 16 || y >= LotHeight * 16 || !LevelExists(level, Stories))
            throw new ArgumentException("Object position is outside the lot");
        var item = current.ObjectById(id);
        if (item is null || (item is XPerson sim && (!current.MoveObjects || !CanEditSim(sim)))) throw new ArgumentException("Object cannot be moved");
        if (!current.CanPickUpObject(item)) throw new InvalidOperationException("Object cannot be moved");
        var lead = MultiTileMembers(current, item).FirstOrDefault() ?? item;
        var oldPosition = lead.Position;
        var oldDirectionFlag = (byte)(1 << (lead[ObjectData.Direction] & 6));
        var lotBeforeMove = lot;
        var oldPortalEdits = CapturePortalWallEdits(current, item, resetToDefault: true);
        var moveDestination = new ObjectPosition(x, y, level);
        var buildMode = ObjectBuildModeType(lead);
        if (!current.MoveObjectFromEditor(item, moveDestination, directionFlag,
                TreeRunner.CreateTransientStack(current, item)))
        {
            var movedViaUpperLanding = false;
            if (buildMode == 3 && moveDestination.Height >= 2)
            {
                var members = MultiTileMembers(current, lead);
                var savedFacing = members.ToDictionary(m => m, m => (m[ObjectData.Direction], m.SavedMultiTileState));
                var targetDir = directionFlag switch { 1 => 0, 4 => 2, 16 => 4, _ => 6 };
                current.FaceCreatedObject(lead, members, (short)targetDir);
                var resolvedValid = TryResolveStairUpperLandingDestination(current, lead, members, moveDestination, out var altDest, out _, out _);
                foreach (var (m, (dir, st)) in savedFacing)
                {
                    m[ObjectData.Direction] = dir;
                    m.SavedMultiTileState = st;
                }
                if (resolvedValid && current.MoveObjectFromEditor(item, altDest, directionFlag, TreeRunner.CreateTransientStack(current, item)))
                    movedViaUpperLanding = true;
            }
            if (!movedViaUpperLanding)
                throw new InvalidOperationException("Object cannot be placed at that position");
        }
        if (item is XPerson moved) current.ResetPersonState(moved);
        ApplyPortalWallEdits(oldPortalEdits);
        ApplyPortalWallEdits(CapturePortalWallEdits(current, item, resetToDefault: false));
        FlushPendingLotUpdates(current);
        if ((buildMode == 6 || oldPosition.Height > 2 || lead.Position.Height > 2) && lot is { } postMoveLot)
        {
            lot = LotTiles.RefreshStructuralFlags(postMoveLot, current.WalkOrder);
            RefreshWorldRoomMaps(current, lot);
        }
        if (item is XPerson)
        {
            ClearBuildHistory();
        }
        else
        {
            if (!liveTokens.TryGetValue(lead.Id, out var token))
            {
                token = new BuildObjectToken(lead.Id);
                liveTokens[lead.Id] = token;
            }
            undoStack.Push(new BuildMoveEdit(token, oldPosition, oldDirectionFlag,
                lead.Position, directionFlag, lotBeforeMove, lot));
            redoStack.Clear();
        }
        return new { moved = true, objectID = (int)id, x = item.Position.X / 16f, y = item.Position.Y / 16f, level = item.Position.Height, canUndo = undoStack.Count > 0, canRedo = redoStack.Count > 0 };
    }

    private object PreviewObject(JsonElement request, bool cursor = false)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (speed != 0) throw new InvalidOperationException("Pause the simulation before editing objects");
        if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active game dialog before editing objects");
        if (current.FamilyBudget is not FamilyBudget budget || (budget.ActiveFamily is null && current[SimulationGlobal.SimlessBuildMode] == 0))
            throw new InvalidOperationException("Object editing requires an active household");

        var hasGuid = request.TryGetProperty("guid", out var guidValue);
        var hasObject = request.TryGetProperty("objectID", out _);
        if (hasGuid == hasObject && !cursor) throw new ArgumentException("Supply either a catalog GUID or an object ID");
        XObject? existing = null;
        if (hasObject && !cursor)
        {
            existing = RequestObject(request, "objectID");
            if ((existing is XPerson sim && !CanEditSim(sim)) || !current.CanPickUpObject(existing)) throw new InvalidOperationException("Object cannot be moved");
        }
        var guid = existing is not null ? unchecked((uint)(existing.TypeRecord?.Key ?? 0))
            : hasGuid && guidValue.TryGetUInt32(out var parsedGuid)
                ? parsedGuid : throw new ArgumentException("guid must be an unsigned 32-bit object GUID");
        if (cursor && guid is not (WallCursorGuid or TerrainCursorGuid)) throw new ArgumentException("Invalid build cursor");
        var entry = registry?.Find(guid) ?? throw new ArgumentException("Object is not in the loaded catalog");
        ObjectCatalogEntry? catalogItem = null;
        if (!cursor && existing is null && (!ObjectCatalog.TryGetEntry(entry, language, CurrentCatalogLotType(), out catalogItem) || catalogItem is null))
            throw new ArgumentException("Object is not a supported catalog item");

        var paint = catalogItem is null ? 0 : CatalogPaint(request, entry);
        var tileX = Coordinate(request, "x");
        var tileY = Coordinate(request, "y");
        var x = tileX;
        var y = tileY;
        short graphic = 0;
        var centered = false;
        if (cursor)
        {
            graphic = request.TryGetProperty("graphic", out var graphicValue) && graphicValue.TryGetInt16(out var parsedGraphic) && parsedGraphic >= 0 && parsedGraphic <= (guid == TerrainCursorGuid ? 4 : 3)
                ? parsedGraphic : throw new ArgumentException("Invalid build cursor graphic");
            centered = request.TryGetProperty("centered", out var centeredValue) && centeredValue.GetBoolean();
            x = x * 16 + (centered ? 8 : 0);
            y = y * 16 + (centered ? 8 : 0);
        }
        var level = request.TryGetProperty("level", out var levelValue) && levelValue.TryGetInt32(out var parsedLevel)
            ? parsedLevel : throw new ArgumentException("level must be an integer");
        var directionFlag = request.TryGetProperty("direction", out var directionValue) && directionValue.TryGetByte(out var parsedDirection)
            ? parsedDirection : throw new ArgumentException("direction must be 1, 4, 16 or 64");
        var direction = directionFlag switch
        {
            1 => 0,
            4 => 2,
            16 => 4,
            64 => 6,
            _ => throw new ArgumentException("direction must be 1, 4, 16 or 64"),
        };
        if (x < 0 || y < 0 || x >= LotWidth * 16 || y >= LotHeight * 16 || !LevelExists(level, Stories))
            throw new ArgumentException("Object position is outside the lot");

        IReadOnlyList<XObject>? group = null;
        XObject? item = null;
        bool valid = false;
        object? ghost;
        object? wallPreview = null;
        var destination = new ObjectPosition(x, y, level);
        IReadOnlyList<object> tiles;
        var effectivePrice = catalogItem?.Price ?? 0;
        try
        {
            var groupGuid = existing is not null && entry.Definition[ObjdField.MasterId] is var masterId and not 0 &&
                entry.Definition[ObjdField.SubIndex] != ushort.MaxValue &&
                registry.Entries.FirstOrDefault(candidate => ReferenceEquals(candidate.File, entry.File) &&
                    candidate.Definition[ObjdField.MasterId] == masterId &&
                    candidate.Definition[ObjdField.SubIndex] == ushort.MaxValue) is { } masterEntry
                ? masterEntry.Guid
                : guid;
            group = current.PlacementPreviewGroupFactory?.Invoke(unchecked((int)groupGuid));
            if (group is { Count: 0 }) throw new ArgumentException("Object group could not be created");
            if (group is { Count: > 0 })
            {
                item = existing is not null
                    ? group.FirstOrDefault(member => member.TypeRecord?.Key == existing.TypeRecord?.Key) ?? group[0]
                    : group[0];
            }
            else
            {
                if (entry.Definition[ObjdField.MasterId] != 0)
                    throw new ArgumentException("Multi-tile object preview is unavailable");
                item = (cursor ? current.BuildCursorFactory : current.PlacementPreviewFactory)?.Invoke(unchecked((int)guid))
                    ?? throw new ArgumentException("Object definition could not be loaded");
                item.Position = new ObjectPosition(-16, -16, level);
                current.Add(item);
                current.InitializeCreatedObject(item);
            }
            var members = group ?? [item];
            if (cursor) foreach (var member in members) member[ObjectData.Graphic] = graphic;
            else if (existing is not null)
            {
                var existingMembers = MultiTileMembers(current, existing);
                foreach (var member in members)
                {
                    var source = existingMembers.FirstOrDefault(candidate => candidate.TypeRecord?.Key == member.TypeRecord?.Key) ?? existing;
                    member.Recolour = source.Recolour;
                    member[ObjectData.Graphic] = source[ObjectData.Graphic];
                    for (var flagIndex = 0; flagIndex < Math.Min(member.DynamicSpriteFlags.Length, source.DynamicSpriteFlags.Length); flagIndex++)
                        member.DynamicSpriteFlags[flagIndex] = source.DynamicSpriteFlags[flagIndex];
                }
            }
            else foreach (var member in members) member.Recolour = paint;
            int? hoveredWallDir = request.TryGetProperty("wallDirection", out var hoveredWallDirEl) &&
                hoveredWallDirEl.ValueKind == JsonValueKind.Number &&
                hoveredWallDirEl.TryGetInt32(out var parsedHoveredWallDir) &&
                parsedHoveredWallDir is >= 0 and <= 3
                ? parsedHoveredWallDir
                : null;
            current.FaceCreatedObject(item, members, (short)direction);
            XObject? previewReferenceObject = null;
            int previewReferenceSlot = -1;
            if (existing is not null)
            {
                var move = current.PreviewEditorMove(existing, destination, directionFlag,
                    TreeRunner.CreateTransientStack(current, existing));
                if (!move.Valid && !cursor && hoveredWallDir is not null)
                {
                    var altDir = (direction + 4) & 7;
                    var altDirFlag = (byte)(1 << altDir);
                    current.FaceCreatedObject(item, members, (short)altDir);
                    var altMove = current.PreviewEditorMove(existing, destination, altDirFlag,
                        TreeRunner.CreateTransientStack(current, existing));
                    if (altMove.Valid)
                    {
                        direction = altDir;
                        directionFlag = altDirFlag;
                        move = altMove;
                    }
                    else
                    {
                        current.FaceCreatedObject(item, members, (short)direction);
                    }
                }
                valid = move.Valid;
                tiles = move.Tiles.Select(tile => (object)new { x = tile.X, y = tile.Y, level = tile.Level }).ToArray();
                previewReferenceObject = move.ReferenceObject;
                previewReferenceSlot = move.ReferenceSlot;
            }
            else
            {
                valid = cursor
                    ? current.CanPlaceObject(item, destination)
                    : current.CanPlaceObjectFromEditor(item, destination, out previewReferenceObject, out previewReferenceSlot);
                if (!valid && !cursor && ObjectBuildModeType(item) == 3 &&
                    TryResolveStairUpperLandingDestination(current, item, members, destination, out var stairAltDestination, out var stairRefObj, out var stairRefSlot))
                {
                    destination = stairAltDestination;
                    previewReferenceObject = stairRefObj;
                    previewReferenceSlot = stairRefSlot;
                    valid = true;
                }
                if (!valid && !cursor && hoveredWallDir is not null)
                {
                    var altDir = (direction + 4) & 7;
                    var altDirFlag = (byte)(1 << altDir);
                    current.FaceCreatedObject(item, members, (short)altDir);
                    if (current.CanPlaceObjectFromEditor(item, destination, out var altRefObj, out var altRefSlot))
                    {
                        direction = altDir;
                        directionFlag = altDirFlag;
                        valid = true;
                        previewReferenceObject = altRefObj;
                        previewReferenceSlot = altRefSlot;
                    }
                    else
                    {
                        current.FaceCreatedObject(item, members, (short)direction);
                    }
                }
                if (!valid && !cursor && ObjectBuildModeType(item) is 3 or 5 && lot is { } currentPreviewLot &&
                    (TryPrepareFireplaceFloors(current, currentPreviewLot, item, members, destination, out var previewUpdatedLot, out var previewFloorCost) ||
                     (ObjectBuildModeType(item) == 3 && TryResolveStairUpperLandingWithFloorPrep(current, currentPreviewLot, item, members, destination, out destination, out previewUpdatedLot, out previewFloorCost))))
                {
                    try
                    {
                        RefreshWorldRoomMaps(current, previewUpdatedLot);
                        valid = current.CanPlaceObjectFromEditor(item, destination, out previewReferenceObject, out previewReferenceSlot);
                        if (valid) effectivePrice += previewFloorCost;
                    }
                    finally
                    {
                        RefreshWorldRoomMaps(current, currentPreviewLot);
                    }
                }
                tiles = current.DiagonalMount(item, destination) != 0
                    ? members.Select(member => SimulationWorld.DiagonalMemberPosition(item, member, destination))
                        .Select(p => (object)new { x = p.X >> 4, y = p.Y >> 4, level = p.Height }).Distinct().ToArray()
                    : PlacementTiles(item, group, destination);
            }
            PositionPreviewMembers(current, item, members, destination, previewReferenceObject, previewReferenceSlot);
            ghost = null;
            if (lot is not null && registry is not null)
            {
                try
                {
                    var exportLot = lot;
                    LotWalls? previewWalls = null;
                    HashSet<(int X, int Y, int Level, int Direction)>? changedWalls = null;
                    IffFile? previewMaterialLot = null;
                    if (cursor && guid == WallCursorGuid && graphic == 2 && centered &&
                        request.TryGetProperty("pattern", out var cursorPatternProp) &&
                        cursorPatternProp.ValueKind == JsonValueKind.Number &&
                        cursorPatternProp.TryGetUInt16(out var cursorPattern) &&
                        LevelExists(level, Stories))
                    {
                        var cursorWallDir = request.TryGetProperty("wallDirection", out var wallDirProp) && wallDirProp.TryGetInt32(out var parsedWallDir)
                            ? parsedWallDir : 0;
                        if (cursorWallDir is < 0 or > 3) throw new ArgumentException("Invalid wallpaper direction");
                        var cursorFill = request.TryGetProperty("fill", out var fillProp) &&
                            fillProp.ValueKind is JsonValueKind.True or JsonValueKind.False && fillProp.GetBoolean();
                        var wallpaperCatalog = wallpaperCatalogCache ??= WallpaperCatalog.Open(game, language);
                        if (cursorPattern == 0 || wallpaperCatalog.Contains(cursorPattern))
                        {
                            var baseCursorPrice = cursorPattern is >= 256 and < 65534 ? wallpaperCatalog.Price(cursorPattern) : 0;
                            var (effectiveCursorPattern, previewWallMap) = ResolveDynamicLotMaterial(
                                lot,
                                ResourceType.Parse("WALm"),
                                cursorPattern,
                                WallpaperCatalog.DynamicEntries(game),
                                id => wallpaperCatalog.SetDynamicPrice(id, baseCursorPrice));
                            if (previewWallMap is not null)
                                previewMaterialLot = SceneExporter.WriteLotMaterialMap(lot, ResourceType.Parse("WALm"), "mLAW", previewWallMap);
                            var originalWalls = LotWalls.Read(lot, level);
                            previewWalls = LotWalls.Read(lot, level);
                            var previewTool = new WallpaperTool(previewWalls, wallpaperCatalog, new UnconstrainedFamilyBudget(), EffectiveLotTiles(lot, current));
                            var erase = cursorPattern == 0;
                            int edge;
                            int side;
                            if (request.TryGetProperty("wallEdge", out var edgeProp) && edgeProp.ValueKind == JsonValueKind.Number && edgeProp.TryGetInt32(out var parsedEdge))
                            {
                                edge = parsedEdge;
                                side = request.TryGetProperty("wallSide", out var sideProp) && sideProp.ValueKind == JsonValueKind.Number && sideProp.TryGetInt32(out var parsedSide)
                                    ? parsedSide : 0;
                            }
                            else
                            {
                                var seg = tileX >= 0 && tileX < LotWalls.Size && tileY >= 0 && tileY < LotWalls.Size
                                    ? (previewWalls[tileX, tileY][0] & 0x30)
                                    : 0;
                                if (seg is 0x10 or 0x20)
                                {
                                    edge = seg;
                                    (_, side) = SceneExporter.DiagonalFacingSlotAndSide(seg, cameraOrientation);
                                }
                                else { edge = 1 << cursorWallDir; side = 0; }
                            }
                            if (cursorFill)
                            {
                                var previewRooms = RoomMap.Build(lot, level, LotWidth, LotHeight);
                                previewTool.Fill(previewRooms, tileX, tileY, effectiveCursorPattern, erase, side);
                            }
                            else
                            {
                                previewTool.Dot(tileX, tileY, edge, side, effectiveCursorPattern, erase);
                            }
                            changedWalls = new HashSet<(int X, int Y, int Level, int Direction)>();
                            for (var sy = 0; sy < LotWalls.Size; sy++)
                            for (var sx = 0; sx < LotWalls.Size; sx++)
                            {
                                var newCell = previewWalls[sx, sy];
                                if ((newCell[0] & 0x30) != 0)
                                {
                                    if (previewWalls.GetPattern(sx, sy, 6) != originalWalls.GetPattern(sx, sy, 6) ||
                                        previewWalls.GetPattern(sx, sy, 7) != originalWalls.GetPattern(sx, sy, 7))
                                    {
                                        for (var d = 0; d < 4; d++) changedWalls.Add((sx, sy, level, d));
                                    }
                                }
                                else
                                {
                                    if (previewWalls.GetPattern(sx, sy, 4) != originalWalls.GetPattern(sx, sy, 4)) changedWalls.Add((sx, sy, level, 0));
                                    if (previewWalls.GetPattern(sx, sy, 5) != originalWalls.GetPattern(sx, sy, 5)) changedWalls.Add((sx, sy, level, 1));
                                    if (previewWalls.GetPattern(sx, sy, 7) != originalWalls.GetPattern(sx, sy, 7)) changedWalls.Add((sx, sy, level, 2));
                                    if (previewWalls.GetPattern(sx, sy, 6) != originalWalls.GetPattern(sx, sy, 6)) changedWalls.Add((sx, sy, level, 3));
                                }
                            }
                        }
                    }

                    var sceneDir = SceneDirectory;
                    var usedFastPath = false;
                    var ghostIds = new HashSet<short>();
                    var ghostEntities = new List<XObject>(members.Count);
                    foreach (var member in members)
                    {
                        if (!cursor && existing is null && member.DynamicSpriteFlags.Length > 0 &&
                            current.DiagonalMount(member, member.Position) != 0 &&
                            member.DynamicSpriteFlags.All(flag => flag == 0) &&
                            member.TypeRecord is { } type && registry.Find(unchecked((uint)type.Key)) is { } mount)
                            SceneExporter.SelectMountPreviewLayer(mount, member);
                        if (ghostIds.Add(member.Id))
                            ghostEntities.Add(member);
                    }
                    if (valid && !cursor && item.RuntimeClass == ObjectClass.Portal)
                        wallPreview = SceneExporter.DoorWallPreview(lot, current, registry, game, sceneDir, animationState,
                            revision, level, wallMode, cameraOrientation, LotWidth, ghostEntities);
                    var ghostLift = !valid && !cursor
                        ? SceneExporter.SharedGhostLift(current, animationState, members, cameraOrientation, LotWidth)
                        : null;
                    if (ghostLift is not null && ghostLift.Values.Any(lift => lift != 0f))
                        tiles = members.Select(member => (object)new
                        {
                            x = member.Position.X >> 4,
                            y = member.Position.Y >> 4,
                            level = member.Position.Height,
                            lift = ghostLift.GetValueOrDefault(member.Position),
                        }).Distinct().ToArray();
                    var savedSlotChildren = new List<(XObject Child, ObjectPosition Position, short Direction, short ContainerId, short ParentId)>();
                    string? scenePath = null;
                    try
                    {
                        if (!cursor && existing is not null)
                        {
                            var existingMembers = MultiTileMembers(current, existing);
                            foreach (var existingMember in existingMembers)
                            {
                                var previewMember = members.FirstOrDefault(candidate => candidate.TypeRecord?.Key == existingMember.TypeRecord?.Key) ?? item;
                                var dirDelta = (previewMember[ObjectData.Direction] - existingMember[ObjectData.Direction]) & 7;
                                foreach (var child in current.EnumerateContainedSlotChildren(existingMember))
                                {
                                    if (!ghostIds.Add(child.Id)) continue;
                                    ghostEntities.Add(child);
                                    savedSlotChildren.Add((child, child.Position, child[ObjectData.Direction], child[ObjectData.ContainerId], child[ObjectData.ParentId]));
                                    child.Position = previewMember.Position;
                                    if ((child.Definition is not { Length: > (int)ObjdField.MasterId } ||
                                         child.Definition[(int)ObjdField.MasterId] == 0) &&
                                        child[ObjectData.RotationNotches] is 0 or 2)
                                    {
                                        child[ObjectData.Direction] = (short)((child[ObjectData.Direction] + dirDelta) & 7);
                                    }
                                    if (child[ObjectData.ContainerId] == existingMember.ClockManagerIndex && previewMember.ClockManagerIndex > 0)
                                        child[ObjectData.ContainerId] = previewMember.ClockManagerIndex;
                                    if (child[ObjectData.ParentId] == existingMember.ClockManagerIndex && previewMember.ClockManagerIndex > 0)
                                        child[ObjectData.ParentId] = previewMember.ClockManagerIndex;
                                }
                            }
                        }

                        if (cursor && existing is null && members.Count == 1 && level <= viewLevel &&
                            SceneExporter.TryBuildCursorGhost(registry, current, house, animationState, revision, sceneDir,
                                guid, item.Id, graphic, destination, direction, cameraOrientation, LotWidth,
                                item.DynamicSpriteFlags, out ghost))
                        {
                            if (changedWalls is { Count: > 0 } && previewWalls is not null)
                            {
                                usedFastPath = SceneExporter.TryBuildWallPaintGhost(
                                    previewMaterialLot ?? lot, current, game, sceneDir, animationState, revision, level, wallMode,
                                    previewWalls, changedWalls, cameraOrientation, LotWidth, out wallPreview);
                                if (!usedFastPath)
                                {
                                    ghost = null;
                                    wallPreview = null;
                                }
                            }
                            else
                            {
                                usedFastPath = true;
                            }
                        }
                        else if (!cursor && (changedWalls is null || changedWalls.Count == 0) &&
                            SceneExporter.TryBuildPlacementGhost(registry, current, house, animationState, revision, sceneDir,
                                ghostEntities, level, cameraOrientation, LotWidth, out ghost, ghostLift))
                        {
                            usedFastPath = true;
                        }

                        if (!usedFastPath)
                        {
                            if (changedWalls is { Count: > 0 } && previewWalls is not null)
                                exportLot = previewWalls.WriteTo(lot);

                            scenePath = SceneExporter.Export(exportLot, current, registry, game, sceneDir, house,
                                1_000_000 + ++previewRevision, Math.Max(level, viewLevel), wallMode, cameraOrientation, cutawayTile, roofsVisible,
                                cutawayRooms: cutawayRooms, cutawaySim: CutawaySimTile(), cutawayZoom: cutawayZoom,
                                showLoweredPortals: true, raiseHoveredWalls: wallpaperBuildToolActive,
                                externalSeasonsPresented: plugins?.PresentsExternalSeasons ?? false);
                            var referenceScenePath = Path.Combine(sceneDir, $"scene-{revision}.json");
                            ghost = SceneExporter.PlacementGhost(scenePath, ghostIds, referenceScenePath,
                                ghostLift is null ? null : ghostEntities.ToDictionary(entity => entity.Id,
                                    entity => ghostLift.GetValueOrDefault(entity.Position)));
                            if (changedWalls is { Count: > 0 })
                                wallPreview = SceneExporter.WallPaintGhost(scenePath, changedWalls, referenceScenePath);
                        }
                    }
                    finally
                    {
                        foreach (var saved in savedSlotChildren)
                        {
                            saved.Child.Position = saved.Position;
                            saved.Child[ObjectData.Direction] = saved.Direction;
                            saved.Child[ObjectData.ContainerId] = saved.ContainerId;
                            saved.Child[ObjectData.ParentId] = saved.ParentId;
                        }
                        if (scenePath is not null)
                        {
                            SimsSimulation.InMemorySessionAssets.DeleteFile(scenePath);
                            if (File.Exists(scenePath)) File.Delete(scenePath);
                        }
                    }
                }
                catch (IOException) { }
                catch (InvalidDataException) { }
            }
        }
        finally
        {
            if (group is { Count: > 0 }) current.RemoveCreatedObjectGroup(group[0]);
            else if (item is not null) current.Remove(item.Id);
        }
        if (!cursor && viewerMode == 2) EnsureTileCursor(current);
        var status = valid && catalogItem is not null && effectivePrice > budget.ReadFamilyBudget() ? "InsufficientFunds" : valid ? "Success" : "CannotPlace";
        return new
        {
            schemaVersion = 1,
            valid = status == "Success",
            wallArt = item is not null && SimulationWorld.IsWallArt(item),
            status,
            direction = (int)directionFlag,
            tiles,
            ghost,
            wallPreview,
        };
    }

    private const uint WallCursorGuid = 0x439u;
    private const uint TerrainCursorGuid = 0x2F39B7A6u;
    private const int TileCursorGuid = 0x437;
    private XObject? tileCursor;

    private void EnsureTileCursor(SimulationWorld current)
    {
        if (tileCursor is not null && current.ObjectById(tileCursor.Id) is not null) return;
        var cursorObject = current.BuildCursorFactory?.Invoke(TileCursorGuid);
        if (cursorObject is null) return;
        cursorObject.Position = new ObjectPosition(-16, -16, 1);
        current.Add(cursorObject);
        current.InitializeCreatedObject(cursorObject);
        tileCursor = cursorObject;
    }
}
