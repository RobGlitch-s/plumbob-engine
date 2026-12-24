using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

internal sealed partial class SimulationServer
{
    private short? customSimSpeed;
    private bool? fameUi;

    private object ApplyClassicCheat(string cmd, string[] tokens)
    {
        var current = world ?? throw new InvalidOperationException("Load a lot first.");
        int Number(int min, int max, int index = 1, int count = 2)
        {
            if (tokens.Length != count || !int.TryParse(tokens[index], out var n) || n < min || n > max)
                throw new ArgumentException($"Usage: {cmd} " + string.Join(" ", Enumerable.Repeat($"<{min}-{max}>", count - 1)));
            return n;
        }
        bool Toggle() => (tokens.Length == 2 ? tokens[1].ToLowerInvariant() : "") switch
        {
            "on" => true, "off" => false, _ => throw new ArgumentException($"Usage: {cmd} on|off")
        };
        switch (cmd)
        {
            case "kid_me":
            case "person_me":
            case "dog_me":
            case "cat_me":
            {
                short id = selectedSim;
                if (tokens.Length > 2 || tokens.Length == 2 && !short.TryParse(tokens[1], out id))
                    throw new ArgumentException($"Usage: {cmd} [object ID]");
                string form = cmd switch { "kid_me" => "child", "person_me" => "adult", "dog_me" => "dog", _ => "cat" };
                if (current.ObjectById(id) is not XPerson target || !CanEditSim(target))
                    throw new InvalidOperationException("Select a Sim who is at home and available.");
                if (current.HasVisibleBlockingDialog) throw new InvalidOperationException("Answer the active dialog first.");
                if (!WardrobeSuitService.Transform(current, target, form))
                    throw new InvalidOperationException($"No compatible {form} appearance is available for this Sim.");
                saveDirty = true;
                break;
            }
            case "magic_book":
            case "cook_book":
                if (tokens.Length != 1) throw new ArgumentException($"Usage: {cmd}");
                var reader = SelectedPerson();
                if (!IsControllableHuman(reader) || current.CreateBookDialog(reader, (byte)(cmd == "magic_book" ? 0 : 1)) == null)
                    throw new InvalidOperationException("Select a Sim and close the current dialog first.");
                break;
            case "ct":
            {
                string[] styles = ["toga", "cow", "luau", "rave", "cost", "nice", "swim", "pj", "disco"];
                var wearer = SelectedPerson();
                int index = tokens.Length == 3 ? Array.IndexOf(styles, tokens[1].ToLowerInvariant()) : -1;
                if (index < 0 || !IsControllableHuman(wearer) || !CanEditSim(wearer) ||
                    !int.TryParse(tokens[2], out var variant) || variant < 0 || variant > (PersonAgeCategory.IsChild(wearer) ? 1 : 9))
                    throw new ArgumentException("Usage: ct <toga|cow|luau|rave|cost|nice|swim|pj|disco> <0-9, children 0-1>");
                wearer[PersonData.CurrentOutfit] = (short)(8 + index);
                wearer[PersonData.CostumeTrunkOffsetHouseParty] = (short)variant;
                saveDirty = true;
                break;
            }
            case "fame_ui":
                if (!HasSuperstarPack()) throw new InvalidOperationException("Superstar is required.");
                fameUi = Toggle();
                break;
            case "alt_add":
            {
                int delta = Number(-255, 255);
                var source = lot ?? throw new InvalidOperationException("Load a lot first.");
                var terrain = LotTerrain.Read(source);
                var data = terrain.Snapshot();
                if (data.Any(value => value + delta is < 0 or > 255))
                    throw new ArgumentException("Height change exceeds terrain limits.");
                for (int i = 0; i < data.Length; i++) data[i] = (byte)(data[i] + delta);
                terrain.Restore(data);
                CommitLandscape(terrain.WriteTo(source));
                break;
            }
            case "money":
                int amount = Number(0, 327679999);
                if (current.FamilyBudget is not FamilyBudget budget || budget.ActiveFamily == null || current[SimulationGlobal.SimlessBuildMode] != 0)
                    throw new InvalidOperationException("Select a household first.");
                budget.AlterFamilyBudget(0, checked(budget.ReadFamilyBudget() - amount));
                saveDirty = true;
                Write(new { type = "state", state = State() });
                return new { applied = true, code = cmd, budget = budget.ReadFamilyBudget() };
            case "sim_speed":
                customSimSpeed = (short)Number(0, 1000);
                current[SimulationGlobal.Speed] = customSimSpeed.Value;
                break;
            case "motives": current.MotivesEnabled = Toggle(); break;
            case "allow_inuse": current.AllowInUse = Toggle(); break;
            case "all_menus": current.AllMenus = Toggle(); break;
            case "pet_control": current.PetControl = Toggle(); ReconcileSelectedSim(current); break;
            case "visitor_control":
                current.VisitorControl = Toggle();
                ReconcileSelectedSim(current);
                break;
            case "map_edit":
                current.MapEdit = Toggle();
                break;
            case "grow_grass":
            {
                var delta = Number(-255, 255);
                var source = lot ?? throw new InvalidOperationException("Load a lot first.");
                var grass = LotGrass.Read(source);
                var tiles = LotTiles.Read(source);
                for (int x = 0; x < LotWalls.Size; x++)
                for (int y = 0; y < LotWalls.Size; y++)
                    if (tiles.InsideLot(x, y)) grass[x, y] -= delta;
                CommitLandscape(grass.WriteTo(source));
                break;
            }
            case "lot_size":
            {
                var size = Number(4, LotWalls.Size);
                if (current.Objects.Values.Any(o => o.Position.X >= 0 && o.Position.Y >= 0 &&
                    o.Position.X < 1024 && o.Position.Y < 1024 && (o.Position.X / 16 >= size || o.Position.Y / 16 >= size)))
                    throw new InvalidOperationException("Move objects inside the new lot boundary first.");
                current[SimulationGlobal.LotSize] = (short)size;
                saveDirty = true;
                break;
            }
            case "edit_size":
            case "lot_border":
            {
                int size = current[SimulationGlobal.LotSize] is >= 4 and <= 64 ? current[SimulationGlobal.LotSize] : LotWalls.Size;
                if (cmd == "lot_border" && cameraOrientation != 0) throw new InvalidOperationException("Use rotation 0 first.");
                int edge = cmd == "edit_size" ? Number(1, size) : 0;
                int left = edge > 0 ? (size - edge) / 2 : Number(0, size, 1, 5);
                int top = edge > 0 ? left : Number(0, size, 2, 5);
                int bottom = edge > 0 ? top + edge : size - Number(0, size, 3, 5);
                int right = edge > 0 ? left + edge : size - Number(0, size, 4, 5);
                if (left >= right || top >= bottom) throw new ArgumentException("Borders leave no editable tiles.");
                ChangeBuildFlags((x, y, _) => x >= left && y >= top && x < right && y < bottom);
                break;
            }
            default: throw new ArgumentException("Sorry: No such cheat.");
        }
        Export();
        Write(new { type = "state", state = State() });
        return new { applied = true, code = cmd, mapEdit = current.MapEdit };
    }

    private void ChangeBuildFlags(Func<int, int, bool, bool> editable)
    {
        var source = lot ?? throw new InvalidOperationException("Load a lot first.");
        var chunk = source.Find(ResourceType.Parse("Arry"), 8) ?? throw new InvalidOperationException("Missing lot boundaries.");
        var grid = LotArray.Read(source, chunk);
        if (grid.Rows != LotWalls.Size || grid.Width != LotWalls.Size || grid.ElementSize != 1)
            throw new InvalidOperationException("Unsupported lot boundaries.");
        var flags = grid.Data.ToArray();
        for (int x = 0; x < LotWalls.Size; x++)
        for (int y = 0; y < LotWalls.Size; y++)
        {
            ref byte value = ref flags[x * LotWalls.Size + y];
            if ((value & 0x20) == 0)
                value = (byte)((value & ~1) | (editable(x, y, (value & 1) != 0) ? 1 : 0));
        }
        CommitLandscape(source.WithChunkDataResized(chunk.Type, chunk.Id, grid.ToChunkData(flags)));
    }

    private void CommitLandscape(IffFile updated)
    {
        undoStack.Push(new ArchitectureEdit(lot!, updated, 0));
        redoStack.Clear();
        lot = updated;
        saveDirty = true;
        RefreshWorldRoomMaps(world!, updated);
    }
}
