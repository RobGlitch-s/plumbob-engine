using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

[Collection("Neighborhoods")]
public sealed class LotSaveIntegrityTests
{
    private static (string TempRoot, string Profile, string UserData, string Session) CreateIsolatedProfile(
        string gameDir,
        params int[] houses)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-save-integrity-" + Guid.NewGuid().ToString("N"));
        var profile = Path.Combine(tempRoot, "runtime", "profiles", "player");
        var userData = Path.Combine(profile, "UserData");
        var session = Path.Combine(tempRoot, "runtime", "sessions", "s1");
        Directory.CreateDirectory(Path.Combine(userData, "Houses"));
        Directory.CreateDirectory(Path.Combine(userData, "Characters"));
        Directory.CreateDirectory(session);

        var srcUser = Directory.Exists(Path.Combine(gameDir, "TemplateUserData", "UserData"))
            ? Path.Combine(gameDir, "TemplateUserData", "UserData")
            : Path.Combine(gameDir, "UserData");

        foreach (var rootFile in new[] { "Neighborhood.iff", "LotLocations.iff", "LotZoning.iff", "StreetNames.iff" })
        {
            var src = Path.Combine(srcUser, rootFile);
            if (!File.Exists(src))
                src = Path.Combine(gameDir, "UserData", rootFile);
            if (File.Exists(src))
                File.Copy(src, Path.Combine(userData, rootFile), overwrite: true);
        }

        foreach (var charFile in Directory.EnumerateFiles(Path.Combine(srcUser, "Characters"), "*.iff"))
        {
            File.Copy(charFile, Path.Combine(userData, "Characters", Path.GetFileName(charFile)), overwrite: true);
        }

        foreach (int h in houses)
        {
            string fileName = $"House{h:D2}.iff";
            string? srcHouse = null;
            foreach (string folder in new[]
                     {
                         Path.Combine(srcUser, "Houses"),
                         Path.Combine(gameDir, "UserData", "Houses"),
                         Path.Combine(gameDir, "TemplateDowntown", "Houses"),
                         Path.Combine(gameDir, "TemplateCommunity", "Houses"),
                         Path.Combine(gameDir, "TemplateVacation", "Houses"),
                     })
            {
                var candidate = Path.Combine(folder, fileName);
                if (File.Exists(candidate))
                {
                    srcHouse = candidate;
                    break;
                }
            }
            if (srcHouse is not null)
                File.Copy(srcHouse, Path.Combine(userData, "Houses", fileName), overwrite: true);
        }

        return (tempRoot, profile, userData, session);
    }

    private static Dictionary<string, string> SnapshotDirectoryHashes(string directory)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!Directory.Exists(directory))
            return map;
        foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(directory, file).Replace('\\', '/');
            map[rel] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
        }
        return map;
    }

    private static List<JsonElement> DrainEvents(MemoryStream stream, StreamWriter writer)
    {
        writer.Flush();
        var text = Encoding.UTF8.GetString(stream.ToArray());
        stream.SetLength(0);
        var list = new List<JsonElement>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var doc = JsonDocument.Parse(line);
            list.Add(doc.RootElement.Clone());
        }
        return list;
    }

    private static JsonElement ResponseFor(IEnumerable<JsonElement> events, string id) =>
        events.First(e =>
            e.TryGetProperty("type", out var t) && t.GetString() == "response" &&
            e.TryGetProperty("id", out var respId) && respId.GetString() == id);

    [InstalledFact]
    public void HomeLot_ExitWithoutSaving_RevertsAllMidLotNeighborhoodCharacterAndHouseMutations_WithoutWarmDaemonBleed()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir();

        var previousNeighborhood = Neighborhoods.Current;
        var (tempRoot, profile, userData, session) = CreateIsolatedProfile(gameDir, 1, 5);
        try
        {
            Neighborhoods.Current = 1;
            var baselineHashes = SnapshotDirectoryHashes(userData);
            Assert.NotEmpty(baselineHashes);

            using var outputStream = new MemoryStream();
            using var writer = new StreamWriter(outputStream, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 5, writer);
            Assert.NotNull(server.World);
            DrainEvents(outputStream, writer);

            var world = server.World!;
            var householdSims = world.WalkOrder.OfType<XPerson>()
                .Where(static p => p[PersonData.FamilyNumber] > 0 && (p.TypeRecord?.Key ?? 0) != 0)
                .ToArray();
            Assert.NotEmpty(householdSims);
            var sim = householdSims[0];
            var simGuid = unchecked((uint)sim.TypeRecord!.Key);
            var neighborId = sim[PersonData.NeighborId];

            world.FamilyBudget!.AlterFamilyBudget(0, 1500);
            world.NeighborInventory(neighborId).Add(7, unchecked((int)0xCAFEBEEFu), 4);
            sim[PersonData.CookingHouseBrokenSkill] = 900;

            world[SimulationGlobal.IsTutorialHouseNoYes] = 1;
            world.RunGenericSimsCallInitialization(0);

            var registry = world.ObjectRegistry!;
            var entryBefore = registry.Find(simGuid)!;
            string simCharRelPath = "Characters/" + Path.GetFileName(entryBefore.Source);
            var headActions = WardrobeSuitService.GetActionList(world, sim, null, 0, headsList: true);
            if (headActions is { Entries.Count: > 1 })
            {
                var currentHead = sim.SavedCharacter?.Parts[4].Item1 ?? string.Empty;
                var altIdx = Enumerable.Range(0, headActions.Entries.Count)
                    .FirstOrDefault(i => !headActions.Entries[i].First.Equals(currentHead, StringComparison.OrdinalIgnoreCase));
                var scopeCtx = WardrobeSuitService.BeginPersonScope(world, sim, InteractionBehaviorScope.Initialize());
                scopeCtx.SetString(0x03, $"{headActions.Entries[altIdx].First},HEAD={headActions.Entries[altIdx].First}");
                WardrobeSuitService.CommitContext(registry, entryBefore, world.Language, scopeCtx, sim);
                world.DispatchNotice(0x20000000, 0);
                DrainEvents(outputStream, writer);
            }

            var makeFrame = new StackFrame(sim.Id, new short[8], [0, 1, 0]);
            var makeCtx = new TreeContext(world, sim, makeFrame);
            Span<byte> makeOperand = [0, 1, 2, 1, 0, 0, 0, 0];
            _ = MakeNewCharacterPrimitive.Execute(makeCtx, makeOperand);
            server.BatchRun(1);
            DrainEvents(outputStream, writer);

            var duringUnsavedPlayHashes = SnapshotDirectoryHashes(userData);
            Assert.Equal(baselineHashes, duringUnsavedPlayHashes);

            Assert.True(server.Handle("""{"id":"exitNoSave","op":"closeLot","save":false}"""));
            Assert.True(ResponseFor(DrainEvents(outputStream, writer), "exitNoSave").GetProperty("ok").GetBoolean());

            var afterUnsavedExitHashes = SnapshotDirectoryHashes(userData);
            Assert.Equal(baselineHashes, afterUnsavedExitHashes);

            Assert.True(server.Handle("""{"id":"open1","op":"openLot","house":1}"""));
            Assert.True(ResponseFor(DrainEvents(outputStream, writer), "open1").GetProperty("ok").GetBoolean());
            Assert.True(server.Handle("""{"id":"save1","op":"save","slot":"manual","lot":true}"""));
            Assert.True(ResponseFor(DrainEvents(outputStream, writer), "save1").GetProperty("ok").GetBoolean());

            var afterSavingOtherHouseHashes = SnapshotDirectoryHashes(userData);
            Assert.Equal(baselineHashes[simCharRelPath], afterSavingOtherHouseHashes[simCharRelPath]);
            Assert.Equal(baselineHashes["Houses/House05.iff"], afterSavingOtherHouseHashes["Houses/House05.iff"]);
        }
        finally
        {
            Neighborhoods.Current = previousNeighborhood;
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [InstalledFact]
    public void AwayTrip_LeaveWithoutSavingDiscardsVisitChanges_WhileReturnHomeAndSaveCommitsAtomically()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir();

        var previousNeighborhood = Neighborhoods.Current;
        var (tempRoot, profile, userData, session) = CreateIsolatedProfile(gameDir, 5, 21, 22);
        try
        {
            Neighborhoods.Current = 1;
            TestGameLocator.RequireFile(Path.Combine(userData, "Houses", "House21.iff"));
            if (!File.Exists(Path.Combine(userData, "Houses", "House22.iff")))
                File.Copy(Path.Combine(userData, "Houses", "House21.iff"), Path.Combine(userData, "Houses", "House22.iff"));

            using var outputStream = new MemoryStream();
            using var writer = new StreamWriter(outputStream, new UTF8Encoding(false)) { AutoFlush = true };
            var server = SimulationServer.Load(gameDir, session, profile, 5, writer);
            DrainEvents(outputStream, writer);

            var homeWorld = server.World!;
            var traveller = homeWorld.WalkOrder.OfType<XPerson>()
                .First(static p => p[PersonData.FamilyNumber] > 0 && (p.TypeRecord?.Key ?? 0) != 0);
            var travellerGuid = traveller.TypeRecord!.Key;
            var familyNumber = traveller[PersonData.FamilyNumber];
            var neighborId = traveller[PersonData.NeighborId];
            var preTripBudget = homeWorld.FamilyBudget!.ReadFamilyBudget();

            homeWorld.PendingLotSwitch = new SimulationWorld.LotSwitchRequest(21, travellerGuid, familyNumber);
            server.BatchRun(1);
            DrainEvents(outputStream, writer);

            var departureSnapshot = SnapshotDirectoryHashes(userData);

            var dtWorld1 = server.World!;
            dtWorld1.FamilyBudget!.AlterFamilyBudget(0, 1200);
            dtWorld1.NeighborInventory(neighborId).Add(7, 0x77778888, 2);

            dtWorld1.PendingLotSwitch = new SimulationWorld.LotSwitchRequest(22, travellerGuid, familyNumber);
            server.BatchRun(1);
            DrainEvents(outputStream, writer);

            var dtWorld2 = server.World!;
            Assert.Equal(2, dtWorld2.NeighborInventory(neighborId).Entries.Where(static e => e.Key1 == 7 && e.Key2 == 0x77778888).Sum(static e => e.Count));

            Assert.Equal(departureSnapshot, SnapshotDirectoryHashes(userData));

            Assert.True(server.Handle("""{"id":"leaveDtUnsaved","op":"closeLot","save":false}"""));
            Assert.True(ResponseFor(DrainEvents(outputStream, writer), "leaveDtUnsaved").GetProperty("ok").GetBoolean());
            Assert.Equal(departureSnapshot, SnapshotDirectoryHashes(userData));

            Assert.True(server.Handle("""{"id":"reopen5","op":"openLot","house":5}"""));
            DrainEvents(outputStream, writer);
            Assert.Equal(preTripBudget, server.World!.FamilyBudget!.ReadFamilyBudget());
            Assert.DoesNotContain(server.World.NeighborInventory(neighborId).Entries, static e => e.Key1 == 7 && e.Key2 == 0x77778888);

            server.World.PendingLotSwitch = new SimulationWorld.LotSwitchRequest(21, travellerGuid, familyNumber);
            server.BatchRun(1);
            DrainEvents(outputStream, writer);

            server.World!.FamilyBudget!.AlterFamilyBudget(0, 400);
            server.World.NeighborInventory(neighborId).Add(7, unchecked((int)0x9999AAAAu), 5);

            server.World.PendingLotSwitch = new SimulationWorld.LotSwitchRequest(-1, travellerGuid, familyNumber);
            server.BatchRun(1);
            DrainEvents(outputStream, writer);

            Assert.Equal(5, server.World!.ActiveLotNumber);
            Assert.True(server.Handle("""{"id":"saveReturned","op":"save","slot":"manual","lot":true}"""));
            Assert.True(ResponseFor(DrainEvents(outputStream, writer), "saveReturned").GetProperty("ok").GetBoolean());

            Assert.True(server.Handle("""{"id":"closeAfterSave","op":"closeLot","save":false}"""));
            DrainEvents(outputStream, writer);

            Assert.True(server.Handle("""{"id":"verify5","op":"openLot","house":5}"""));
            DrainEvents(outputStream, writer);
            Assert.Equal(preTripBudget - 400, server.World!.FamilyBudget!.ReadFamilyBudget());
            Assert.Equal(5, server.World.NeighborInventory(neighborId).Entries.Where(static e => unchecked((uint)e.Key2) == 0x9999AAAAu).Sum(static e => e.Count));
        }
        finally
        {
            Neighborhoods.Current = previousNeighborhood;
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void AtomicSaveCommitter_InterruptedMidCommitJournal_RollsBackOverwritesDeletesAndNewFiles()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "sims-journal-recovery-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempRoot);
            string housePath = Path.Combine(tempRoot, "UserData", "Houses", "House05.iff");
            string nghPath = Path.Combine(tempRoot, "UserData", "Neighborhood.iff");
            string deletedCharPath = Path.Combine(tempRoot, "UserData", "Characters", "User00015.iff");
            string addedCharPath = Path.Combine(tempRoot, "UserData", "Characters", "User00999.iff");

            Directory.CreateDirectory(Path.GetDirectoryName(housePath)!);
            Directory.CreateDirectory(Path.GetDirectoryName(deletedCharPath)!);

            byte[] origHouse = "original-house-05-bytes"u8.ToArray();
            byte[] origNgh = "original-neighborhood-bytes"u8.ToArray();
            byte[] origChar = "original-char-00015-bytes"u8.ToArray();
            File.WriteAllBytes(housePath, origHouse);
            File.WriteAllBytes(nghPath, origNgh);
            File.WriteAllBytes(deletedCharPath, origChar);

            string journalDir = Path.Combine(tempRoot, ".save-journal");
            Directory.CreateDirectory(journalDir);
            File.WriteAllBytes(Path.Combine(journalDir, "orig-0.bin"), origHouse);
            File.WriteAllBytes(Path.Combine(journalDir, "orig-1.bin"), origNgh);
            File.WriteAllBytes(Path.Combine(journalDir, "orig-2.bin"), origChar);

            string manifestJson = JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                txId = "crashed-tx",
                entries = new object[]
                {
                    new { index = 0, targetPath = housePath, hadOriginal = true },
                    new { index = 1, targetPath = nghPath, hadOriginal = true },
                    new { index = 2, targetPath = deletedCharPath, hadOriginal = true },
                    new { index = 3, targetPath = addedCharPath, hadOriginal = false },
                },
            });
            File.WriteAllText(Path.Combine(journalDir, "manifest.json"), manifestJson);

            File.WriteAllBytes(housePath, "partially-committed-new-house"u8.ToArray());
            File.Delete(deletedCharPath);
            File.WriteAllBytes(addedCharPath, "partially-added-new-char"u8.ToArray());
            File.WriteAllBytes(nghPath + ".save-tmp-crashed-tx", "staged-ngh"u8.ToArray());

            bool recovered = AtomicSaveCommitter.RecoverIfNeeded(tempRoot);
            Assert.True(recovered);

            Assert.Equal(origHouse, File.ReadAllBytes(housePath));
            Assert.Equal(origNgh, File.ReadAllBytes(nghPath));
            Assert.True(File.Exists(deletedCharPath));
            Assert.Equal(origChar, File.ReadAllBytes(deletedCharPath));
            Assert.False(File.Exists(addedCharPath));
            Assert.False(Directory.Exists(journalDir));
            Assert.Empty(Directory.GetFiles(tempRoot, "*.save-tmp-*", SearchOption.AllDirectories));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
