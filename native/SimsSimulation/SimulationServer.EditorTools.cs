using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Ferramentas de edição extras (Plumbob Engine – versão em português):
//  - "eyedropper": diz o que está num ponto do lote (objeto, piso, papel de parede ou tipo de parede)
//    para o cliente pegar o mesmo item do catálogo, como o conta-gotas do The Sims 2.
//  - "lightingPreview": hora usada só para a iluminação enquanto o jogador está nos modos Comprar/Construir.
internal sealed partial class SimulationServer
{
    private static readonly int[] EyedropperFenceStyles = [2, 12, 13, 14];

    private int? lightingPreviewMinutes;

    // A hora de visualização só vale nos modos Comprar/Construir; no modo Viver volta a hora real.
    private int? EffectiveLightingPreview => editingView ? lightingPreviewMinutes : null;

    private void SyncLightingPreview()
    {
        var previous = SceneLighting.PreviewMinutes;
        SceneLighting.PreviewMinutes = EffectiveLightingPreview;
        if (previous != SceneLighting.PreviewMinutes)
        {
            // Os Gráficos Aprimorados recebem a hora pelo plugin; avisa o plugin para republicar.
            plugins?.RefreshPack("local.lighting");
        }
    }

    private object LightingPreview(JsonElement request)
    {
        int? minutes = null;
        if (request.TryGetProperty("minutes", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed))
            minutes = Math.Clamp(parsed, 0, 24 * 60 - 1);

        lightingPreviewMinutes = minutes;
        SyncLightingPreview();
        if (world is not null && lot is not null)
            Export();

        return new { minutes = lightingPreviewMinutes, active = EffectiveLightingPreview is not null };
    }

    private object Eyedropper(JsonElement request)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        var currentLot = lot ?? throw new InvalidOperationException("There is no loaded native lot.");
        var target = request.TryGetProperty("target", out var targetValue) && targetValue.ValueKind == JsonValueKind.String
            ? targetValue.GetString()
            : null;

        int Number(string name) => request.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var parsed)
            ? parsed
            : throw new ArgumentException($"{name} must be an integer");

        switch (target)
        {
            case "object":
            {
                var objectId = Number("objectID");
                var currentRegistry = registry;
                if (currentRegistry is null)
                    return new { kind = "none" };
                var item = current.WalkOrder.FirstOrDefault(candidate => (int)candidate.Id == objectId);
                if (item is null || item is XPerson)
                    return new { kind = "none" };

                foreach (var candidate in EyedropperCandidates(current, item))
                {
                    var guid = unchecked((uint)(candidate.TypeRecord?.Key ?? 0));
                    if (guid == 0 || currentRegistry.Find(guid) is not { } entry)
                        continue;

                    foreach (var option in new[] { entry, currentRegistry.FindAlternativeType(entry) })
                    {
                        if (option is null)
                            continue;
                        if (ObjectCatalog.TryGetEntry(option, language, CurrentCatalogLotType(), out var catalogItem) && catalogItem is not null)
                        {
                            var buildModeType = option.Definition[ObjdField.RoomSort] == 0 ? (int)option.Definition[ObjdField.BuildModeType] : 0;
                            return new
                            {
                                kind = "object",
                                guid = catalogItem.Guid,
                                price = catalogItem.Price,
                                name = catalogItem.Name,
                                buildModeType,
                            };
                        }
                    }
                }

                return new { kind = "none" };
            }

            case "floor":
            {
                var x = Number("x");
                var y = Number("y");
                var level = Number("level");
                if (x < 0 || y < 0 || x >= LotFloors.Size || y >= LotFloors.Size || !LevelExists(level, Stories))
                    return new { kind = "none" };

                int pattern = LotFloors.Read(currentLot, level)[x, y];
                if (pattern is 0 or >= 65534)
                    return new { kind = "none" };

                return new
                {
                    kind = "floor",
                    pattern = CatalogPatternId(currentLot, "FLRm", pattern, FloorCatalog.DynamicEntries(game)),
                };
            }

            case "wall":
            {
                var x = Number("x");
                var y = Number("y");
                var level = Number("level");
                var bit = Number("edge");
                var side = request.TryGetProperty("side", out _) ? Number("side") : 0;
                if (bit is not (1 or 2 or 4 or 8 or 0x10 or 0x20) || x < 1 || y < 1 ||
                    x > LotWalls.Size - 2 || y > LotWalls.Size - 2 || !LevelExists(level, Stories))
                {
                    return new { kind = "none" };
                }

                var walls = LotWalls.Read(currentLot, level);
                if ((walls[x, y][0] & bit) != bit)
                    return new { kind = "none" };

                if (bit == 0x10) side = side == 0 ? 4 : side;
                else if (bit == 0x20) side = side == 0 ? 1 : side;

                // Mesma regra do WallpaperTool.Dot.
                var slot = bit switch { 1 => 4, 2 => 5, 4 => 7, 8 => 6, _ => side is 1 or 2 ? 6 : 7 };
                int style = bit switch
                {
                    1 => walls.GetStyle(x, y, 0),
                    2 => walls.GetStyle(x, y, 1),
                    4 => walls.GetStyle(x + 1, y, 0),
                    8 => walls.GetStyle(x, y + 1, 1),
                    _ => walls.GetStyle(x, y, 1),
                };

                int pattern = walls.GetPattern(x, y, slot);
                if (EyedropperFenceStyles.Contains(style) || pattern == 0)
                {
                    if (style == 0)
                        return new { kind = "none" };
                    return new { kind = "wallStyle", style };
                }

                return new
                {
                    kind = "wallpaper",
                    pattern = CatalogPatternId(currentLot, "WALm", pattern, WallpaperCatalog.DynamicEntries(game)),
                };
            }

            default:
                throw new ArgumentException("target must be object, floor or wall");
        }
    }

    // Objetos de vários tiles: o catálogo usa o objeto "mestre", não a peça clicada.
    private static IEnumerable<XObject> EyedropperCandidates(SimulationWorld current, XObject item)
    {
        yield return item;
        var master = (int)item.MultiTileMasterId;
        if (master == 0)
            yield break;

        foreach (var other in current.WalkOrder)
        {
            if (ReferenceEquals(other, item) || other is XPerson)
                continue;
            if ((int)other.Id == master || (int)other.MultiTileMasterId == master)
                yield return other;
        }
    }

    // Padrões de conteúdo personalizado ficam guardados no lote com outro número; volta para o número do catálogo.
    private static int CatalogPatternId(IffFile currentLot, string mapType, int pattern, IReadOnlyList<DynamicMaterialEntry> entries)
    {
        if (pattern is < 256 or >= 65534)
            return pattern;

        var map = SceneExporter.ReadLotMaterialMap(currentLot, ResourceType.Parse(mapType));
        if (!map.TryGetValue((ushort)pattern, out var fileName))
            return pattern;

        return entries.FirstOrDefault(entry => string.Equals(entry.FileName, fileName, StringComparison.OrdinalIgnoreCase))?.PatternId ?? pattern;
    }
}
