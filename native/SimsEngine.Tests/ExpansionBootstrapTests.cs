using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

public class ExpansionBootstrapTests
{
    [InstalledFact]
    public void MysteryManKeepsHisAppearanceAndLocalizedName()
    {
        var game = TestGameLocator.Locate();
        Assert.NotNull(game);
        var lot = Path.Combine(game, "UserData", "Houses", "House05.iff");
        TestGameLocator.RequireFile(lot);
        var loaded = WorldBootstrap.Load(game, lot, language: 4);
        var entry = loaded.Registry.Find(ObjectEntry.TravelingSalesman);
        Assert.NotNull(entry);
        var visitor = Assert.IsType<XPerson>(loaded.World.ObjectFactory!((int)entry.Guid));
        Assert.Equal("Der Rätselhafte Reisende", visitor.TypeRecord!.CatalogName);
        Assert.Equal(0, visitor.AnimatorBodyStringMode);
        var original = Assert.IsType<PersonCharacter>(visitor.SavedCharacter);
        Assert.Equal("SpellboundMAFat_TravelSales", original.Parts[0].Item1);
        Assert.Equal("CSpellboundMA_TravelSales", original.Parts[4].Item1);
        var context = new InteractionBehaviorRuntimeContext();
        for (byte language = 1; language <= 20; language++)
        {
            WardrobeSuitService.PopulateContextFromEntry(null, entry, language, context, false);
            Assert.StartsWith("SpellboundMAFat_TravelSales,", context.StringAt(2));
            Assert.StartsWith("CSpellboundMA_TravelSales,", context.StringAt(3));
            Assert.Equal("male", context.StringAt(13));
        }

        var stale = original.Parts.ToArray();
        stale[0] = ("b007fafit_01", "BODY=b007fafitlgt_hipy");
        stale[4] = ("c003fa_longhair", "HEAD-HEAD=c003falgt_longhair02");
        var saved = original with { Parts = stale };
        Assert.Equal(original.Parts, SavedLotObjectLoader.RestoreNpcAppearance(entry, saved).Parts);
        Assert.Same(original, SavedLotObjectLoader.RestoreNpcAppearance(entry, original));
    }

    private static (SimulationWorld World, string UserData) CreateTestEnvironment()
    {
        var world = new SimulationWorld();
        world.ObjectFactory = guid =>
        {
            var obj = new XObject((short)(world.WalkOrder.Count + 1), PrimitiveTestWorld.Definition());
            obj.TypeRecord = new TypeRecord(guid);
            return obj;
        };
        var tempUserData = Path.Combine(Path.GetTempPath(), $"sims-userdata-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempUserData);
        var zoningBytes = ChunkBuilder.File(
            ("STR#", 1, new ChunkBuilder()
                .S16(-3).S16(2)
                .U8(1).CString("1, residential").CString("")
                .U8(1).CString("25, community").CString("")
                .ToArray())
        );
        File.WriteAllBytes(Path.Combine(tempUserData, "LotZoning.iff"), zoningBytes);
        return (world, tempUserData);
    }

    private static Family CreateTestFamily()
    {
        var (file, chunk) = new ChunkBuilder().U8(0).U8(0).U8(0).U8(0).S32(7).Tag("IMAF")
            .S32(1).S32(1).S32(20000).S32(0).S32(0).U32(1).U32(0)
            .InFile("FAMI", 1);
        return Family.Read(file, chunk);
    }

    [Fact]
    public void EnsureSpellboundController_CreatesControllerOnResidentialLot()
    {
        var (world, userData) = CreateTestEnvironment();
        try
        {
            var activeFamily = CreateTestFamily();

            var controller = ExpansionBootstrap.EnsureSpellboundController(world, userData, house: 1, activeFamily);
            Assert.NotNull(controller);
            Assert.Equal(ExpansionBootstrap.SpellboundControllerGuid, controller.TypeRecord?.Key);
            Assert.Contains(controller, world.WalkOrder);

            var duplicate = ExpansionBootstrap.EnsureSpellboundController(world, userData, house: 1, activeFamily);
            Assert.Null(duplicate);
            Assert.Single(world.WalkOrder, o => o.TypeRecord?.Key == ExpansionBootstrap.SpellboundControllerGuid);

            var (worldWithKit, userData2) = CreateTestEnvironment();
            var kit = worldWithKit.Add(new XObject(10, PrimitiveTestWorld.Definition()));
            kit.TypeRecord = new TypeRecord(ExpansionBootstrap.MagicStarterKitGuid);
            var controllerWithKit = ExpansionBootstrap.EnsureSpellboundController(worldWithKit, userData2, house: 1, activeFamily);
            Assert.Null(controllerWithKit);

            var (commWorld, userData3) = CreateTestEnvironment();
            var commController = ExpansionBootstrap.EnsureSpellboundController(commWorld, userData3, house: 25, activeFamily);
            Assert.Null(commController);

            var (emptyWorld, userData4) = CreateTestEnvironment();
            var emptyController = ExpansionBootstrap.EnsureSpellboundController(emptyWorld, userData4, house: 1, activeFamily: null);
            Assert.Null(emptyController);
        }
        finally
        {
            try { Directory.Delete(userData, true); } catch { }
        }
    }

    [Fact]
    public void EnsurePhonePlugins_DiscoversAllFiveExpansionPlugins()
    {
        var (world, userData) = CreateTestEnvironment();
        try
        {
            ExpansionBootstrap.EnsurePhonePlugins(world);

            Assert.Equal(5, ExpansionBootstrap.ExpansionPhonePluginGuids.Length);
            foreach (var guid in ExpansionBootstrap.ExpansionPhonePluginGuids)
            {
                var plugin = world.WalkOrder.FirstOrDefault(o => o.TypeRecord?.Key == guid);
                Assert.NotNull(plugin);
                Assert.Equal(1, plugin[ObjectData.Category]);
            }

            ExpansionBootstrap.EnsurePhonePlugins(world);
            Assert.Equal(5, world.WalkOrder.Count);
        }
        finally
        {
            try { Directory.Delete(userData, true); } catch { }
        }
    }

    [Fact]
    public void EnsurePhonePlugins_StressTest_TenCalls_MaintainsIdempotencyAndCategoryOne()
    {
        var (world, userData) = CreateTestEnvironment();
        try
        {
            for (int i = 0; i < 10; i++)
            {
                ExpansionBootstrap.EnsurePhonePlugins(world);

                Assert.Equal(5, world.WalkOrder.Count);

                foreach (var guid in ExpansionBootstrap.ExpansionPhonePluginGuids)
                {
                    var matching = world.WalkOrder.Where(o => o.TypeRecord?.Key == guid).ToList();
                    Assert.Single(matching);
                    Assert.Equal(1, matching[0][ObjectData.Category]);
                }
            }
        }
        finally
        {
            try { Directory.Delete(userData, true); } catch { }
        }
    }

    [Fact]
    public void EnsureSpellboundController_StressTest_CommunityLotAndStarterKit_NeverSpawns()
    {
        var (world, userData) = CreateTestEnvironment();
        try
        {
            var activeFamily = CreateTestFamily();

            for (int i = 0; i < 5; i++)
            {
                var controller = ExpansionBootstrap.EnsureSpellboundController(world, userData, house: 25, activeFamily);
                Assert.Null(controller);
                Assert.DoesNotContain(world.WalkOrder, o => o.TypeRecord?.Key == ExpansionBootstrap.SpellboundControllerGuid);
            }

            var (worldWithKit, userData2) = CreateTestEnvironment();
            try
            {
                var kit = worldWithKit.Add(new XObject(50, PrimitiveTestWorld.Definition()));
                kit.TypeRecord = new TypeRecord(ExpansionBootstrap.MagicStarterKitGuid);

                for (int i = 0; i < 5; i++)
                {
                    var controller = ExpansionBootstrap.EnsureSpellboundController(worldWithKit, userData2, house: 1, activeFamily);
                    Assert.Null(controller);
                    Assert.DoesNotContain(worldWithKit.WalkOrder, o => o.TypeRecord?.Key == ExpansionBootstrap.SpellboundControllerGuid);
                }
            }
            finally
            {
                try { Directory.Delete(userData2, true); } catch { }
            }

            foreach (var invalidHouse in new[] { 0, -1, -50 })
            {
                var controller = ExpansionBootstrap.EnsureSpellboundController(world, userData, invalidHouse, activeFamily);
                Assert.Null(controller);
            }
        }
        finally
        {
            try { Directory.Delete(userData, true); } catch { }
        }
    }

    [Fact]
    public void EnsureGlobalSimObjects_PrunesCommunityTrolleyControllersOnResidentialLotIncludingHouse7()
    {
        var world = new SimulationWorld { ActiveLotNumber = 7 };
        world.StateClasses.Add(new StateClassEntry(7, 1));
        var village = world.Add(new XObject(10, PrimitiveTestWorld.Definition()));
        village.TypeRecord = new TypeRecord(unchecked((int)0xDDEBF1B8));
        var pedMarker = world.Add(new XObject(11, PrimitiveTestWorld.Definition()));
        pedMarker.TypeRecord = new TypeRecord(unchecked((int)0x3F79F92C));
        var visitorTrolley = world.Add(new XObject(12, PrimitiveTestWorld.Definition()));
        visitorTrolley.TypeRecord = new TypeRecord(0x5DA82330);

        ExpansionBootstrap.EnsureGlobalSimObjects(world, new ObjectRegistry());

        Assert.DoesNotContain(world.WalkOrder, o => o.TypeRecord?.Key == unchecked((int)0xDDEBF1B8));
        Assert.DoesNotContain(world.WalkOrder, o => o.TypeRecord?.Key == unchecked((int)0x3F79F92C));
        Assert.DoesNotContain(world.WalkOrder, o => o.TypeRecord?.Key == 0x5DA82330);
    }

    [Fact]
    public void ObjectCatalog_IncludesMultiTileMasterWithZeroNumGraphicsWhenSubTilesHaveGraphics()
    {
        static byte[] ObjdBytes(ushort masterId, ushort subIndex, ushort numGraphics, uint guid, ushort roomSort, ushort functionFlags, ushort price)
        {
            var fields = new ushort[105];
            fields[(int)ObjdField.Version1] = 138;
            fields[(int)ObjdField.NumGraphics] = numGraphics;
            fields[(int)ObjdField.Type] = 4;
            fields[(int)ObjdField.MasterId] = masterId;
            fields[(int)ObjdField.SubIndex] = subIndex;
            fields[(int)ObjdField.Guid1] = unchecked((ushort)guid);
            fields[(int)ObjdField.Guid2] = unchecked((ushort)(guid >> 16));
            fields[(int)ObjdField.Price] = price;
            fields[(int)ObjdField.RoomSort] = roomSort;
            fields[(int)ObjdField.FunctionFlags] = functionFlags;
            var builder = new ChunkBuilder();
            foreach (var field in fields) builder.U16(field);
            return builder.ToArray();
        }

        var iff = new IffFile(ChunkBuilder.File(
            ("OBJD", 16807, ObjdBytes(masterId: 1, subIndex: ushort.MaxValue, numGraphics: 0, guid: 0x2ECDB068, roomSort: 0x04, functionFlags: 0x40, price: 349)),
            ("OBJD", 16808, ObjdBytes(masterId: 1, subIndex: 0, numGraphics: 36, guid: 0x2ECDF862, roomSort: 0, functionFlags: 0, price: 0)),
            ("OBJD", 16809, ObjdBytes(masterId: 0, subIndex: 0, numGraphics: 0, guid: 0x9AEC67D9, roomSort: 0x08, functionFlags: 0x01, price: 0))
        ), "PetBathTest.iff");

        var masterChunk = iff.Find(ResourceType.Objd, 16807)!;
        var masterEntry = new ObjectEntry(0, ObjectScan.Unleashed, "PetBathTest.iff", iff, masterChunk, Objd.Read(iff, masterChunk), null);
        Assert.True(ObjectCatalog.TryGetEntry(masterEntry, 1, CatalogLotType.Residential, out var catalogItem));
        Assert.NotNull(catalogItem);
        Assert.Equal(349, catalogItem!.Price);

        var singleZeroChunk = iff.Find(ResourceType.Objd, 16809)!;
        var singleZeroEntry = new ObjectEntry(1, ObjectScan.ExpansionShared, "PetBathTest.iff", iff, singleZeroChunk, Objd.Read(iff, singleZeroChunk), null);
        Assert.False(ObjectCatalog.TryGetEntry(singleZeroEntry, 1, CatalogLotType.Residential, out _));
    }
}
