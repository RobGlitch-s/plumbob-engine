using System.Text;
using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class SimulationServer
{
    private static readonly PersonData[] EditorTraits =
    [
        PersonData.NeatQuietPersonality, PersonData.OutgoingFriendlyPersonality,
        PersonData.ActivePlayfulPersonality, PersonData.PlayfulSmartPersonality, PersonData.NiceLoyalPersonality
    ];

    private object EditCharacter(JsonElement? update = null)
    {
        if (world?.ObjectById(selectedSim) is not XPerson sim || !CanEditSim(sim) ||
            !IsControllableHuman(sim) || world.HasVisibleBlockingDialog ||
            registry?.Find(PersonGuid(sim)) is not { Scan: ObjectScan.People } entry ||
            !world.Neighbors.TryGetValue(sim[PersonData.NeighborId], out var neighbor))
            throw new InvalidOperationException("Select a Sim at home to edit.");
        var file = entry.File;
        var chunk = file.Find(ResourceType.Ctss, entry.Definition[ObjdField.CatalogStringsId])
            ?? throw new InvalidOperationException("Missing character description.");
        var table = StringTable.Read(file, chunk);
        var values = table.ForLanguage(language).ToList();
        while (values.Count < 2) values.Add("");
        var context = new InteractionBehaviorRuntimeContext();
        WardrobeSuitService.PopulateContextFromEntry(registry, entry, language, context, false);
        var gender = sim[PersonData.Gender] == 1 ? "f" : "m";
        var ages = PersonAgeCategory.IsChild(sim) && sim.Youth == YouthStage.Toddler && sim.PendingYouth == null ? plugins?.AgeCreation : null;
        var age = ages != null ? "toddler" : PersonAgeCategory.IsChild(sim) ? "child" : "adult";
        var skin = context.StringAt(15)?.ToLowerInvariant() switch { "med" => "med", "drk" => "drk", _ => "lgt" };
        var traits = EditorTraits.Select(field => (int)sim[field]).ToArray();
        if (update is not { } request)
        {
            var choices = HouseholdAppearance.Catalog(game, registry, gender, age, skin, ages);
            int Index(AppearanceChoice[] options, int slot)
            {
                var suit = context.StringAt(slot) ?? "";
                var texture = suit[(suit.LastIndexOf('=') + 1)..].Trim();
                return Array.FindIndex(options, choice => choice.Texture.Equals(texture, StringComparison.OrdinalIgnoreCase));
            }
            return new
            {
                applied = true, code = "edit_char", objectID = sim.Id, guid = entry.Guid,
                gender, age, skin, name = world.SimDisplayName(sim), bio = values[1].ReplaceLineEndings("\n"),
                personality = traits, zodiac = (int)sim[PersonData.Zodiac],
                headIndex = Index(choices.Heads, 3),
                bodyIndex = ages == null ? Index(choices.Bodies, 2) : Array.FindIndex(ages.Looks.ToddlerOutfits,
                    outfit => AvatarSceneGeometry.WearingYouth(sim, ages.Outfit(outfit)))
            };
        }

        if (request.GetProperty("guid").GetUInt32() != entry.Guid || request.GetProperty("objectID").GetInt16() != sim.Id)
            throw new InvalidOperationException("The selected Sim has changed.");
        var member = request.GetProperty("member");
        var name = member.GetProperty("name").GetString()?.Trim() ?? "";
        var bio = member.GetProperty("bio").GetString() ?? "";
        var personality = member.GetProperty("personality").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        if (name.Length == 0 || Encoding.UTF8.GetByteCount(name) > 25 || name.Any(char.IsControl) ||
            !SimsNative.Plugins.PluginBiography.ValidText(bio) || personality.Length != 5 ||
            (!traits.SequenceEqual(personality) && (personality.Any(p => p is < 0 or > 1000 || p % 100 != 0) || personality.Sum() > 2500)))
            throw new ArgumentException("Invalid name, biography or personality.");
        var newSkin = member.GetProperty("skin").GetString()!;
        var catalog = HouseholdAppearance.Catalog(game, registry, gender, age, newSkin, ages);
        void SetChoice(int slot, string key, AppearanceChoice[] options)
        {
            var id = member.GetProperty(key).GetString();
            if (id == null && skin == newSkin) return;
            var choice = options.FirstOrDefault(c => c.Id == id) ?? throw new ArgumentException("Invalid appearance.");
            context.SetString(slot, choice.Replacement);
        }
        int? toddlerOutfit = null;
        if (ages == null) SetChoice(2, "bodyChoice", catalog.Bodies);
        else
        {
            if (member.GetProperty("bodyChoice").GetString() is { } worn)
            {
                toddlerOutfit = HouseholdAppearance.ToddlerOutfit(catalog, worn);
                if (toddlerOutfit < 0) throw new ArgumentException("Invalid appearance.");
            }
            if (skin != newSkin)
            {
                var saved = context.StringAt(2) ?? "";
                var texture = saved[(saved.LastIndexOf('=') + 1)..].Trim().Replace("chd" + skin, "chd" + newSkin, StringComparison.OrdinalIgnoreCase);
                var bodies = HouseholdAppearance.Catalog(game, registry, gender, "child", newSkin).Bodies;
                var body = bodies.FirstOrDefault(choice => choice.Texture.Equals(texture, StringComparison.OrdinalIgnoreCase)) ??
                    bodies[entry.Guid % bodies.Length];
                context.SetString(2, body.Replacement);
            }
        }
        SetChoice(3, "headChoice", catalog.Heads);
        context.SetString(15, newSkin);
        values[0] = name;
        values[1] = bio;
        file = file.WithChunkDataResized(chunk.Type, chunk.Id, table.WriteLanguageValues(values, language));
        var stored = StringTable.Read(file, file.Find(chunk.Type, chunk.Id)!).ForLanguage(language);
        if (stored[0] != name || stored[1] != bio) throw new ArgumentException("Unsupported characters in name or biography.");
        WardrobeSuitService.CommitContext(registry, entry with { File = file }, language, context, sim);
        neighbor.Name = sim.Name = name;
        if (!traits.SequenceEqual(personality))
        {
            for (int i = 0; i < EditorTraits.Length; i++)
                neighbor.PersonData[(int)EditorTraits[i]] = sim[EditorTraits[i]] = (short)personality[i];
            var zodiac = member.TryGetProperty("zodiac", out var z) && z.ValueKind == JsonValueKind.Number &&
                z.TryGetInt16(out short sign) && sign is >= 1 and <= 12 ? sign : Neighborhoods.ComputeExportZodiac(neighbor.PersonData) ?? 1;
            neighbor.PersonData[(int)PersonData.Zodiac] = sim[PersonData.Zodiac] = (short)zodiac;
        }
        if (toddlerOutfit is { } clothes) plugins!.DressToddler(sim, entry.Guid, clothes);
        world.SavePersonRecord(sim);
        saveDirty = true;
        Export();
        Write(new { type = "state", state = State() });
        return new { applied = true, objectID = sim.Id };
    }
}
