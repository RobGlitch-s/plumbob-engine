using System.Globalization;
using System.Text;

namespace Local.Generations;

internal sealed class Person(uint guid)
{
    public uint Guid { get; } = guid;
    public int Days { get; set; }
    public int ExtraDays { get; set; }
    public uint FirstParent { get; set; }
    public uint SecondParent { get; set; }
    public uint Carrier { get; set; }
    public int Clothes { get; set; }
    public bool KnowsRhyme { get; set; }
    public int PottyLessons { get; set; }
    public int WagonLessons { get; set; }
    public bool CanTalk { get; set; }
    public bool CanWalk { get; set; }
    public bool FromCrib { get; set; }
    public bool Child { get; set; }
    public bool Female { get; set; }
    public bool Dead { get; set; }
    public bool Elder { get; set; }
    public bool KnowsDance { get; set; }
    public bool Partied { get; set; }
    public int Pension { get; set; }
    public int HungryMinutes { get; set; }
    public string Name { get; set; } = "";
}

internal static class PeopleStore
{
    private const string CountKey = "people";
    private const string ChunkPrefix = "people.";
    private const int ChunkLength = 3800;
    private const int MaxNameLength = 48;
    private const char FieldSeparator = '|';
    private const char RecordSeparator = '\n';

    public static Dictionary<uint, Person> Read(IDictionary<string, string> values)
    {
        var people = new Dictionary<uint, Person>();
        if (!values.TryGetValue(CountKey, out var rawCount) ||
            !int.TryParse(rawCount, NumberStyles.None, CultureInfo.InvariantCulture, out var count))
            return people;
        var text = new StringBuilder();
        for (var index = 0; index < count; index++)
            if (values.TryGetValue(ChunkPrefix + index.ToString(CultureInfo.InvariantCulture), out var chunk)) text.Append(chunk);
        foreach (var line in text.ToString().Split(RecordSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = line.Split(FieldSeparator);
            if (fields.Length < 7 ||
                !uint.TryParse(fields[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var guid) ||
                !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) ||
                !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var extra) ||
                !uint.TryParse(fields[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var first) ||
                !uint.TryParse(fields[4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var second))
                continue;
            people[guid] = new Person(guid)
            {
                Days = Math.Max(0, days),
                ExtraDays = Math.Max(0, extra),
                FirstParent = first,
                SecondParent = second,
                Clothes = fields[5].Contains('1') ? 1 : fields[5].Contains('2') ? 2 : fields[5].Contains('3') ? 3 : 0,
                KnowsRhyme = fields[5].Contains('r'),
                PottyLessons = Math.Min(3, fields[5].Count(c => c == 'p')),
                WagonLessons = Math.Min(3, fields[5].Count(c => c == 's')),
                CanTalk = fields[5].Contains('v'),
                CanWalk = fields[5].Contains('w'),
                FromCrib = fields[5].Contains('y'),
                Child = fields[5].Contains('c'),
                Female = fields[5].Contains('f'),
                Dead = fields[5].Contains('d'),
                Elder = fields[5].Contains('e'),
                KnowsDance = fields[5].Contains('t'),
                Partied = fields[5].Contains('b'),
                Name = fields[6],
                Carrier = fields.Length > 8 && uint.TryParse(fields[8], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var carrier) ? carrier : 0,
                HungryMinutes = fields.Length > 9 && int.TryParse(fields[9], NumberStyles.None, CultureInfo.InvariantCulture, out var hungry) ? hungry : 0,
                Pension = fields.Length > 7 && int.TryParse(fields[7], NumberStyles.None, CultureInfo.InvariantCulture, out var pension)
                    ? pension
                    : 0,
            };
        }
        return people;
    }

    public static void Write(IDictionary<string, string> values, Dictionary<uint, Person> people)
    {
        var chunks = new List<string>();
        var current = new StringBuilder();
        foreach (var person in people.Values.OrderBy(person => person.Guid))
        {
            var line = string.Join(FieldSeparator,
                person.Guid.ToString("x8", CultureInfo.InvariantCulture),
                person.Days.ToString(CultureInfo.InvariantCulture),
                person.ExtraDays.ToString(CultureInfo.InvariantCulture),
                person.FirstParent.ToString("x8", CultureInfo.InvariantCulture),
                person.SecondParent.ToString("x8", CultureInfo.InvariantCulture),
                (person.Clothes == 0 ? "" : person.Clothes.ToString(CultureInfo.InvariantCulture)) + (person.CanTalk ? "v" : "") +
                new string('p', person.PottyLessons) + new string('s', person.WagonLessons) + (person.KnowsRhyme ? "r" : "") +
                (person.CanWalk ? "w" : "") + (person.FromCrib ? "y" : "") + (person.Child ? "c" : "") + (person.Female ? "f" : "") + (person.Dead ? "d" : "") +
                (person.Elder ? "e" : "") + (person.Partied ? "b" : "") + (person.KnowsDance ? "t" : "") + "-",
                Clean(person.Name),
                person.Pension.ToString(CultureInfo.InvariantCulture)) +
                (person.Carrier == 0 && person.HungryMinutes == 0 ? "" : FieldSeparator + person.Carrier.ToString("x8", CultureInfo.InvariantCulture)) +
                (person.HungryMinutes == 0 ? "" : FieldSeparator + person.HungryMinutes.ToString(CultureInfo.InvariantCulture)) + RecordSeparator;
            if (current.Length > 0 && current.Length + line.Length > ChunkLength)
            {
                chunks.Add(current.ToString());
                current.Clear();
            }
            current.Append(line);
        }
        if (current.Length > 0) chunks.Add(current.ToString());

        var previous = values.TryGetValue(CountKey, out var rawCount) &&
                       int.TryParse(rawCount, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? count : 0;
        for (var index = 0; index < chunks.Count; index++)
        {
            var key = ChunkPrefix + index.ToString(CultureInfo.InvariantCulture);
            if (!values.TryGetValue(key, out var existing) || existing != chunks[index]) values[key] = chunks[index];
        }
        for (var index = chunks.Count; index < previous; index++)
            values.Remove(ChunkPrefix + index.ToString(CultureInfo.InvariantCulture));
        var newCount = chunks.Count.ToString(CultureInfo.InvariantCulture);
        if (rawCount != newCount) values[CountKey] = newCount;
    }

    private static string Clean(string name)
    {
        var cleaned = new string(name.Where(ch => ch != FieldSeparator && !char.IsControl(ch)).ToArray()).Trim();
        return cleaned.Length > MaxNameLength ? cleaned[..MaxNameLength] : cleaned;
    }
}
