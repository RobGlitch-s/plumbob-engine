using System.Runtime.CompilerServices;

namespace SimsEngine.Formats;

public sealed record StringEntry(string Value, string Comment, byte Language);

public sealed class StringTable
{
    public short Format { get; }
    public IReadOnlyList<StringEntry> Entries { get; }

    public bool ReadBySimsExe => Format != -4;

    public bool Truncated { get; }

    private StringTable(short format, IReadOnlyList<StringEntry> entries, bool truncated)
    {
        Format = format;
        Entries = entries;
        Truncated = truncated;
    }

    private static readonly ConditionalWeakTable<IffChunk, StringTable> Parsed = new();
    private Dictionary<byte, string[]>? _languages;

    public static IReadOnlyList<string> CachedLanguage(IffFile file, IffChunk chunk, byte language)
    {
        if (!Parsed.TryGetValue(chunk, out var table))
        {
            table = Read(file, chunk);
            Parsed.AddOrUpdate(chunk, table);
        }
        lock (table)
        {
            table._languages ??= new Dictionary<byte, string[]>();
            if (!table._languages.TryGetValue(language, out var strings))
            {
                strings = [.. table.ForLanguage(language)];
                if (chunk.Type == ResourceType.Ctss && chunk.Id == 2000 && strings.Length > 0)
                    strings[0] = table.CharacterName(language);
                table._languages[language] = strings;
            }
            return strings;
        }
    }

    public static StringTable Read(IffFile file, IffChunk chunk)
    {
        var reader = file.Reader(chunk);
        var entries = new List<StringEntry>();
        if (reader.Remaining < 2) return new StringTable(0, entries, false);
        var format = reader.S16();
        var truncated = false;
        switch (format)
        {
            case -1:
                for (int index = 0, count = reader.S16(); index < count; index++)
                    entries.Add(new StringEntry(reader.CString(1), "", 0));
                break;
            case -2:
                for (int index = 0, count = reader.S16(); index < count; index++)
                    entries.Add(new StringEntry(reader.CString(1), reader.CString(1), 0));
                break;
            case -3:
                for (int index = 0, count = reader.S16(); index < count; index++)
                {
                    var language = reader.U8();
                    var decodeLanguage = language == 0 ? (byte)1 : language;
                    entries.Add(new StringEntry(reader.CString(decodeLanguage), reader.CString(decodeLanguage), language));
                }
                break;
            case -4:
                for (int set = 0, sets = reader.U8(); set < sets; set++)
                    for (int index = 0, count = reader.U16(); index < count; index++)
                    {
                        reader.U8();
                        var value = reader.VariableLengthString();
                        var comment = reader.VariableLengthString();
                        entries.Add(new StringEntry(value, comment, (byte)(set + 1)));
                    }
                break;
            default:
                if (format < 0) break;
                for (var index = 0; index < format; index++)
                {
                    var length = reader.Remaining > 0 ? reader.U8() : -1;
                    if (length < 0 || length > reader.Remaining)
                    {
                        truncated = true;
                        break;
                    }
                    var bytes = reader.Bytes(length).ToArray();
                    for (var at = 0; at < bytes.Length; at++)
                        bytes[at] = bytes[at] switch { 0xA1 => (byte)'o', 0xD5 => (byte)'\'', var other => other };
                    entries.Add(new StringEntry(ResourceReader.Decode(bytes, 1), "", 0));
                }
                break;
        }
        return new StringTable(format, entries, truncated);
    }

    public IReadOnlyList<string> ForLanguage(byte language)
    {
        if (Format != -3) return Entries.Select(entry => entry.Value).ToList();
        var chosen = Pick(language);
        if (chosen.Count == 0 && language != 1) chosen = PickEnglishFallback();
        if (chosen.Count == 0 && Entries.Count > 0 && Entries.All(e => e.Language == Entries[0].Language))
            return Entries.Select(e => e.Value).ToList();
        return chosen;
    }

    public string GetString(int index, byte language)
    {
        if (index < 0) return string.Empty;
        var list = ForLanguage(language);
        if (index < list.Count && !string.IsNullOrEmpty(list[index])) return list[index];
        if (language != 1)
        {
            var english = ForLanguage(1);
            if (index < english.Count && !string.IsNullOrEmpty(english[index])) return english[index];
        }
        return string.Empty;
    }

    public string CharacterName(byte language)
    {
        var name = GetString(0, language);
        if (language == 1 || !Entries.Any(e => e.Language == language && e.Value == name &&
            e.Comment.Contains("##Unleashed -- Needs Translation", StringComparison.Ordinal))) return name;
        var original = GetString(0, 1);
        var bio = GetString(1, language);
        return original.Length > 0 && bio == GetString(1, 1) && bio.Contains(original, StringComparison.Ordinal)
            ? original : name;
    }

    public byte[] WriteWithValue(int number, string value, byte language)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        var entries = Entries.ToList();
        var target = Entries.Any(entry => entry.Language == language) ? language : (byte)1;
        var seen = 0;
        var at = entries.FindIndex(entry => entry.Language == target && ++seen == number);
        if (at < 0) throw new ArgumentOutOfRangeException(nameof(number), "The table has no such string.");
        entries[at] = entries[at] with { Value = value };
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write((short)-3);
        writer.Write(checked((short)entries.Count));
        foreach (var entry in entries)
        {
            var encoding = ResourceReader.EncodingForLanguage(entry.Language);
            writer.Write(entry.Language);
            writer.Write(encoding.GetBytes(entry.Value));
            writer.Write((byte)0);
            writer.Write(encoding.GetBytes(entry.Comment));
            writer.Write((byte)0);
        }
        writer.Flush();
        return output.ToArray();
    }

    public byte[] WriteLanguageValues(IReadOnlyList<string> values, byte language)
    {
        ArgumentNullException.ThrowIfNull(values);
        var entries = Entries.ToList();
        if (Format != -3)
        {
            var normalizedLang = language == 0 ? (byte)1 : language;
            var converted = new List<StringEntry>(Math.Max(entries.Count, values.Count));
            for (var i = 0; i < values.Count; i++)
            {
                var comment = i < entries.Count ? entries[i].Comment : string.Empty;
                converted.Add(new StringEntry(values[i] ?? string.Empty, comment, normalizedLang));
            }
            return EncodeFormatMinusThree(converted);
        }

        var target = entries.Any(entry => entry.Language == language)
            ? language
            : entries.Any(entry => entry.Language == 1)
                ? (byte)1
                : entries.Any(entry => entry.Language == 0)
                    ? (byte)0
                    : (language == 0 ? (byte)1 : language);

        var indices = new List<int>();
        for (var i = 0; i < entries.Count; i++)
            if (entries[i].Language == target)
                indices.Add(i);

        var common = Math.Min(indices.Count, values.Count);
        for (var i = 0; i < common; i++)
            entries[indices[i]] = entries[indices[i]] with { Value = values[i] ?? string.Empty };

        if (values.Count > indices.Count)
        {
            var insertAt = indices.Count > 0 ? indices[^1] + 1 : entries.Count;
            var emitLanguage = target == 0 ? (byte)1 : target;
            for (var i = indices.Count; i < values.Count; i++)
                entries.Insert(insertAt++, new StringEntry(values[i] ?? string.Empty, string.Empty, emitLanguage));
        }

        return EncodeFormatMinusThree(entries);
    }

    public static byte[] CreateLanguageValues(IReadOnlyList<string> values, byte language = 1)
    {
        ArgumentNullException.ThrowIfNull(values);
        var emitLanguage = language == 0 ? (byte)1 : language;
        var entries = values.Select(v => new StringEntry(v ?? string.Empty, string.Empty, emitLanguage)).ToList();
        return EncodeFormatMinusThree(entries);
    }

    private static byte[] EncodeFormatMinusThree(IReadOnlyList<StringEntry> entries)
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write((short)-3);
        writer.Write(checked((short)entries.Count));
        foreach (var entry in entries)
        {
            var encodeLang = entry.Language == 0 ? (byte)1 : entry.Language;
            var encoding = ResourceReader.EncodingForLanguage(encodeLang);
            writer.Write(entry.Language);
            writer.Write(encoding.GetBytes(entry.Value));
            writer.Write((byte)0);
            writer.Write(encoding.GetBytes(entry.Comment));
            writer.Write((byte)0);
        }
        writer.Flush();
        return output.ToArray();
    }

    private List<string> Pick(byte language)
    {
        var result = new List<string>();
        var previous = -1;
        var number = 0;
        foreach (var entry in Entries)
        {
            var entryLanguage = entry.Language == 0 ? language : entry.Language;
            if (entryLanguage != previous)
            {
                number = 0;
                previous = entryLanguage;
            }
            if (entryLanguage != language) continue;
            if (number < result.Count) result[number] = entry.Value;
            else result.Add(entry.Value);
            number++;
        }
        return result;
    }

    private List<string> PickEnglishFallback()
    {
        var result = new List<string>();
        var previous = -1;
        var number = 0;
        foreach (var entry in Entries)
        {
            var entryLanguage = entry.Language == 0 ? (byte)1 : entry.Language;
            if (entryLanguage != previous)
            {
                number = 0;
                previous = entryLanguage;
            }
            if (entryLanguage != 1) continue;
            if (number < result.Count) result[number] = entry.Value;
            else result.Add(entry.Value);
            number++;
        }
        return result;
    }
}
