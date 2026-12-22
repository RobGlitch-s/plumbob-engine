using SimsEngine.Formats;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace SimsEngine.Content;

public enum TreeScope
{
    Primitive,
    Global,
    Private,
    SemiGlobal,
}

public sealed record BehaviorScope(IffFile Global, IffFile Private, IffFile? SemiGlobal) : Simulation.ITreeTable
{
    private static readonly ConditionalWeakTable<IffFile, Dictionary<ushort, short[]>> ConstantOverrides = new();
    private static readonly ConditionalWeakTable<IffFile, ConcurrentDictionary<ushort, Bhav?>> BhavCache = new();
    private static readonly ConditionalWeakTable<IffFile, ConcurrentDictionary<ushort, Bcon?>> BconCache = new();
    public int? ObjectKey { get; init; }
    public ushort AnimationTableId { get; init; }
    private static readonly StringComparison[] NamePasses =
    [
        StringComparison.OrdinalIgnoreCase,
        StringComparison.OrdinalIgnoreCase,
    ];
    public static TreeScope ScopeOf(short id) => id switch
    {
        >= 0x100 and < 0x1000 => TreeScope.Global,
        >= 0x1000 and < 0x2000 => TreeScope.Private,
        >= 0x2000 and < 0x2329 => TreeScope.SemiGlobal,
        _ => TreeScope.Primitive,
    };

    public IffFile? FileFor(short id) => ScopeOf(id) switch
    {
        TreeScope.Global => Global,
        TreeScope.Private => Private,
        TreeScope.SemiGlobal => SemiGlobal,
        _ => null,
    };

    private static readonly HashSet<string> LoggedMalformedChunks = new(StringComparer.OrdinalIgnoreCase);

    private static void LogMalformedChunkOnce(IffFile file, string kind, ushort id, Exception error)
    {
        string key = $"{file.Source}#{kind}:{id}";
        lock (LoggedMalformedChunks)
        {
            if (!LoggedMalformedChunks.Add(key))
                return;
        }
        Console.Error.WriteLine($"Native content: skipping malformed {kind} #{id} in {file.Source}: {error.Message}");
    }

    public byte[]? StringTableBytes(short treeId, ushort tableId, int oneBasedIndex, byte language)
    {
        var file = FileFor(treeId);
        if (oneBasedIndex <= 0 || file is null) return null;
        var chunk = file.Find(ResourceType.Str, tableId) ?? file.Find(ResourceType.Ctss, tableId);
        if (chunk is null) return null;

        try
        {
            var table = StringTable.Read(file, chunk);
            if (!table.ReadBySimsExe) return null;
            var strings = table.ForLanguage(language);
            return oneBasedIndex <= strings.Count
                ? ResourceReader.EncodingForLanguage(language == 0 ? (byte)1 : language).GetBytes(strings[oneBasedIndex - 1])
                : null;
        }
        catch (ResourceFormatException error)
        {
            LogMalformedChunkOnce(file, "STR#", tableId, error);
            return null;
        }
    }

    public Bhav? Find(short id)
    {
        var file = FileFor(id);
        if (file is null) return null;
        var uid = (ushort)id;
        var cache = BhavCache.GetOrCreateValue(file);
        if (cache.TryGetValue(uid, out var cached)) return cached;
        var chunk = file.Find(ResourceType.Bhav, uid);
        if (chunk is null)
        {
            cache.TryAdd(uid, null);
            return null;
        }
        try
        {
            var decoded = AdaptBehavior(file, uid, Bhav.Read(file, chunk));
            cache.TryAdd(uid, decoded);
            return decoded;
        }
        catch (ResourceFormatException error)
        {
            LogMalformedChunkOnce(file, "BHAV", uid, error);
            cache.TryAdd(uid, null);
            return null;
        }
    }

    public IReadOnlyList<short>? Constants(ushort id, bool allowTuningOverride = false)
    {
        var file = id switch
        {
            >= 0x1000 and < 0x2000 => Private,
            >= 0x2000 and < 0x2329 => SemiGlobal,
            >= 0x100 and < 0x1000 => Global,
            _ => null,
        };
        if (file is null) return null;
        var cache = BconCache.GetOrCreateValue(file);
        if (!cache.TryGetValue(id, out var bcon))
        {
            var chunk = file.Find(ResourceType.Bcon, id);
            if (chunk is null)
            {
                cache.TryAdd(id, null);
                return null;
            }
            try
            {
                bcon = Bcon.Read(file, chunk);
                cache.TryAdd(id, bcon);
            }
            catch (ResourceFormatException error)
            {
                LogMalformedChunkOnce(file, "BCON", id, error);
                cache.TryAdd(id, null);
                return null;
            }
        }
        if (bcon is null) return null;
        if (allowTuningOverride && bcon.TuningOverride && ReferenceEquals(file, Private) &&
            ConstantOverrides.TryGetValue(Private, out var overrides))
        {
            lock (overrides)
                if (overrides.TryGetValue(id, out var values)) return values;
        }
        return bcon.Constants;
    }

    public void SetConstantOverride(ushort id, IReadOnlyList<short>? values)
        => SetConstantOverrideForFile(Private, id, values);

    internal static void SetConstantOverrideForFile(IffFile privateFile, ushort id, IReadOnlyList<short>? values)
    {
        var overrides = ConstantOverrides.GetOrCreateValue(privateFile);
        lock (overrides)
        {
            if (values is null) overrides.Remove(id);
            else overrides[id] = values.ToArray();
        }
    }

    public void ClearConstantOverrides()
        => ClearConstantOverridesForFile(Private);

    internal static void ClearConstantOverridesForFile(IffFile privateFile)
    {
        if (!ConstantOverrides.TryGetValue(privateFile, out var overrides)) return;
        lock (overrides) overrides.Clear();
    }

    public short FindNamedTree(string name)
    {
        if (string.IsNullOrEmpty(name)) return 0;
        var files = new[] { Private, SemiGlobal, Global };
        foreach (var comparison in NamePasses)
        foreach (var file in files)
        {
            if (file is null) continue;
            var chunk = file.OfType(ResourceType.Bhav)
                .FirstOrDefault(candidate => string.Equals(candidate.Label, name, comparison));
            if (chunk is not null) return (short)chunk.Id;
        }
        return 0;
    }

    private static bool IsVanillaRoachesFile(IffFile file) =>
        file.Find(ResourceType.Objd, 16807) is { Data.Length: >= 32 } objd &&
        System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(objd.Data.Span.Slice(28, 4)) == 0x4415A98Eu;

    private static Bhav AdaptVisitLotsQuery(IffFile file, ushort id, Bhav tree)
    {
        var index = id == 8679 ? 1 : 0;
        var name = Path.GetFileName(file.Source);
        if (id == 8256
            ? !name.Equals("CatGlobals.iff", StringComparison.OrdinalIgnoreCase) && !name.Equals("DogGlobals.iff", StringComparison.OrdinalIgnoreCase)
            : !name.Equals("PersonGlobals.iff", StringComparison.OrdinalIgnoreCase)) return tree;

        var steps = tree.Instructions;
        if (index >= steps.Count ||
            steps[index] is not { Opcode: 1, Operand: [0x2c, 0, 0, 0, 0, 0, 0, 0] } query ||
            query.TrueTarget >= steps.Count || query.TrueTarget >= BhavInstruction.Error ||
            steps[query.TrueTarget] is not { Opcode: 2, Operand: [0, 0, 1, 0, 0, 2, 8, 7] }) return tree;

        // Visit Lots asks its Windows module whether the player is visiting. Without it, Temp 0 is false.
        var adapted = steps.ToArray();
        adapted[index] = query with { Opcode = 2, Operand = [0, 0, 0, 0, 0, 5, 8, 7] };
        Console.Error.WriteLine($"Plumbob Engine: using standard visitor behavior for {name} BHAV {id} (Visit Lots).");
        return new Bhav(tree.Signature, tree.Type, tree.StoredArgumentCount, tree.StoredLocalCount,
            tree.TreeVersion, adapted, tree.TrailingBytes);
    }

    private static Bhav AdaptCoupleInteractions(IffFile file, ushort id, Bhav tree)
    {
        var name = Path.GetFileName(file.Source);
        var steps = tree.Instructions;
        if (id == 8281)
        {
            if (!name.Equals("PersonGlobals.iff", StringComparison.OrdinalIgnoreCase) ||
                steps.Count != 14 ||
                steps[12] is not { Opcode: 2, TrueTarget: 4, FalseTarget: BhavInstruction.ReturnFalse,
                    Operand: [65, 0, 65, 0, 0, 16, 18, 19] } ||
                steps[4] is not { Opcode: 2, Operand: [61, 0, 61, 0, 0, 2, 19, 18] }) return tree;
            return Redirect(12, 4);
        }

        if (file.Find(ResourceType.Objd, 16807) is not { Data.Length: >= 32 } objd ||
            System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(objd.Data.Span[28..]) is not
                (0x3317A9CFu or 0xFD4FB8E4u or 0xEFF48A36u)) return tree;
        // Flirt calls a shared test that also sets the stack object and is used by the baby check.
        if (id is 4124 or 4293 or 4295 or 4299 && steps.Count > 43 && steps[43] is { Opcode: 4226, TrueTarget: 3, FalseTarget: 41 } &&
            steps[41] is { Opcode: 2, Operand: [3, 0, 25, 0, 0, 4, 25, 7] }) return Redirect(43, 3);

        return id switch
        {
            4126 or 4283 or 4339 or 4341 or 4343 when HasPenalty(67, 66, 23, [3, 0, 25, 0, 0, 4, 25, 7]) => Redirect(67, 23),
            4172 or 4331 or 4333 or 4335 when HasPenalty(47, 48, 3, [3, 0, 30, 0, 0, 4, 25, 7]) => Redirect(47, 3),
            4228 when HasPenalty(34, 36, 9, [4, 0, 80, 0, 0, 5, 25, 7]) => Redirect(34, 9),
            _ => tree
        };

        bool HasPenalty(int check, int penalty, int resume, ReadOnlySpan<byte> operand) =>
            steps.Count > Math.Max(check, penalty) &&
            steps[check] is { Opcode: 2, Operand: [65, 0, 65, 0, 0, 2, 18, 19] } branch &&
            branch.TrueTarget == penalty && branch.FalseTarget == resume &&
            steps[penalty] is { Opcode: 2 } adjust && adjust.TrueTarget == resume &&
            adjust.Operand.AsSpan().SequenceEqual(operand);

        Bhav Redirect(int index, byte target)
        {
            var adapted = steps.ToArray();
            adapted[index] = adapted[index] with { TrueTarget = target, FalseTarget = target };
            return new Bhav(tree.Signature, tree.Type, tree.StoredArgumentCount, tree.StoredLocalCount,
                tree.TreeVersion, adapted, tree.TrailingBytes);
        }
    }

    private static Bhav AdaptBehavior(IffFile file, ushort id, Bhav decoded)
    {
        if (id is 8281 or 4124 or 4126 or 4172 or 4228 or 4283 or 4293 or 4295 or 4299 or 4331 or 4333 or 4335 or 4339 or 4341 or 4343)
            return AdaptCoupleInteractions(file, id, decoded);
        if (id is 8256 or 8320 or 8679) return AdaptVisitLotsQuery(file, id, decoded);
        if (id is not (4097 or 4098) || !IsVanillaRoachesFile(file)) return decoded;

        if (id == 4098 &&
            decoded.Instructions.Count == 1 &&
            decoded.Instructions[0].Opcode == 2 &&
            decoded.Instructions[0].TrueTarget == BhavInstruction.ReturnTrue &&
            decoded.Instructions[0].FalseTarget == BhavInstruction.ReturnFalse)
        {
            BhavInstruction[] checkInstructions =
            [
                new(2, BhavInstruction.ReturnFalse, 1, [0x02, 0x00, 0x01, 0x00, 0x00, 0x02, 0x01, 0x07], false),
                new(2, BhavInstruction.ReturnTrue, 2, [0x00, 0x00, 0x01, 0x00, 0x00, 0x02, 0x09, 0x07], false),
                new(321, BhavInstruction.ReturnTrue, BhavInstruction.ReturnFalse, [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff], false),
            ];
            return new Bhav(decoded.Signature, decoded.Type, decoded.StoredArgumentCount, decoded.StoredLocalCount,
                decoded.TreeVersion, checkInstructions, decoded.TrailingBytes);
        }

        if (id == 4097 &&
            decoded.Instructions.Count == 18 &&
            decoded.Instructions[0].Opcode == 27 &&
            decoded.Instructions[8].Opcode == 2 &&
            decoded.Instructions[9].Opcode == 281 &&
            decoded.Instructions[10].Opcode == 44 &&
            decoded.Instructions[10].TrueTarget == BhavInstruction.ReturnTrue)
        {
            var instructions = new BhavInstruction[38];
            for (var i = 0; i < 18; i++) instructions[i] = decoded.Instructions[i];
            instructions[0] = instructions[0] with { TrueTarget = 18, FalseTarget = 19 };
            instructions[3] = new(2, 1, BhavInstruction.Error, [0x00, 0x00, 0x5e, 0x01, 0x00, 0x07, 0x19, 0x07], false);
            instructions[8] = instructions[8] with { TrueTarget = 9, FalseTarget = 23 };
            instructions[9] = instructions[9] with { TrueTarget = 25, FalseTarget = 4 };
            instructions[10] = instructions[10] with { TrueTarget = 24, FalseTarget = 10 };
            instructions[18] = new(288, BhavInstruction.ReturnTrue, 21, [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff], false);
            instructions[19] = new(45, 18, 20, [0x04, 0x00, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00], false);
            instructions[20] = new(27, 18, BhavInstruction.ReturnFalse, [0x00, 0x00, 0xff, 0xff, 0x00, 0x00, 0x04, 0x00], false);
            instructions[21] = new(2, BhavInstruction.ReturnTrue, 22, [0x02, 0x00, 0x01, 0x00, 0x00, 0x02, 0x01, 0x07], false);
            instructions[22] = new(272, 2, BhavInstruction.Error, [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff], false);
            instructions[23] = new(2, 10, BhavInstruction.Error, [0x22, 0x00, 0x01, 0x00, 0x00, 0x05, 0x04, 0x07], false);
            instructions[24] = new(2, 26, BhavInstruction.Error, [0x02, 0x00, 0x01, 0x00, 0x00, 0x05, 0x01, 0x07], false);
            instructions[25] = new(2, 34, BhavInstruction.Error, [0x22, 0x00, 0x01, 0x00, 0x00, 0x05, 0x04, 0x07], false);
            instructions[26] = new(273, 27, BhavInstruction.Error, [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00], false);
            instructions[27] = new(2, 28, BhavInstruction.ReturnTrue, [0x03, 0x00, 0x00, 0x00, 0x00, 0x00, 0x0e, 0x07], false);
            instructions[28] = new(2, 29, BhavInstruction.Error, [0x00, 0x00, 0x00, 0x00, 0x00, 0x05, 0x0a, 0x07], false);
            instructions[29] = new(31, 30, BhavInstruction.ReturnTrue, [0x8e, 0xa9, 0x15, 0x44, 0x84, 0x0a, 0x00, 0x00], false);
            instructions[30] = new(2, 29, 35, [0x02, 0x00, 0x01, 0x00, 0x00, 0x02, 0x01, 0x07], false);
            instructions[31] = new(2, 32, BhavInstruction.Error, [0x02, 0x00, 0x00, 0x00, 0x00, 0x05, 0x19, 0x0a], false);
            instructions[32] = new(2, 33, BhavInstruction.Error, [0x00, 0x00, 0x0b, 0x00, 0x00, 0x05, 0x0a, 0x03], false);
            instructions[33] = new(13, BhavInstruction.ReturnTrue, BhavInstruction.ReturnTrue, [0x01, 0x02, 0x00, 0x06, 0x00, 0x00, 0x00, 0x00], false);
            instructions[34] = new(44, 36, 34, [0x0d, 0x00, 0x01, 0x00, 0x00, 0x20, 0x00, 0x00], false);
            instructions[35] = new(288, 29, 31, [0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff], false);
            instructions[36] = new(2, 37, BhavInstruction.Error, [0x02, 0x00, 0x01, 0x00, 0x00, 0x05, 0x01, 0x07], false);
            instructions[37] = new(273, BhavInstruction.ReturnTrue, BhavInstruction.Error, [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00], false);
            return new Bhav(decoded.Signature, decoded.Type, decoded.StoredArgumentCount, decoded.StoredLocalCount,
                decoded.TreeVersion, instructions, decoded.TrailingBytes);
        }

        return decoded;
    }
}

public sealed class GlobalLibrary
{
    private readonly Lock _loadLock = new();
    private readonly Dictionary<string, IffFile?> _files = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Func<ReadOnlyMemory<byte>>> _sources = new(StringComparer.OrdinalIgnoreCase);

    public string? Folder { get; }
    public IffFile? Global { get; }
    public List<(string Name, string Error)> Missing { get; } = new();

    private GlobalLibrary(string? folder)
    {
        Folder = folder;
        if (folder is null) return;
        foreach (var path in Directory.EnumerateFiles(folder).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (path.EndsWith(".far", StringComparison.OrdinalIgnoreCase))
            {
                var archive = FarArchive.Open(path);
                foreach (var entry in archive.Entries)
                    _sources.TryAdd(Path.GetFileName(entry.Name.Replace('\\', '/')), () => archive.Read(entry));
            }
            else _sources[Path.GetFileName(path)] = () => File.ReadAllBytes(path);
        }
        Global = Load("Global");
    }

    public static GlobalLibrary Open(string game) => new(
        ObjectRegistry.Resolve(game, @"GameData\Global") ?? ObjectRegistry.Resolve(game, "Global"));

    public IffFile? Load(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var key = Path.HasExtension(name) ? name : name + ".iff";
        lock (_loadLock)
        {
            if (_files.TryGetValue(key, out var file)) return file;
            if (!_sources.TryGetValue(key, out var source)) { Missing.Add((name, "not found")); return _files[key] = null; }
            try { file = new IffFile(source(), key); }
            catch (ResourceFormatException error) { Missing.Add((name, error.Message)); file = null; }
            return _files[key] = file;
        }
    }

    public BehaviorScope? ScopeOf(ObjectEntry entry) =>
        Global is null ? null : new BehaviorScope(Global, entry.File, entry.SemiGlobal is { } name ? Load(name) : null)
        {
            ObjectKey = unchecked((int)entry.Guid),
            AnimationTableId = entry.Definition[ObjdField.AnimTableId],
        };
}
