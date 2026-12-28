using SimsNative.Plugins;
using static SimsNative.Plugins.PlumbobUI;
using Wells = SimsSDL.UI.SimsVectorUiKit.CreationWells;
using Meters = SimsSDL.UI.SimsVectorUiKit.PersonalityMeters;

namespace SimsSDL.UI;

internal sealed class HouseholdCreationLayout
{
    internal static readonly string[] Traits = ["Neat", "Outgoing", "Active", "Playful", "Nice"];
    internal static readonly HouseholdCreationLayout Sim = new(CreateSim());
    internal static HouseholdCreationLayout With(PluginCreationAgeButton age) => new(CreateSim(age));
    internal static readonly HouseholdCreationLayout Family = new(CreateFamily());

    internal readonly record struct Icon(string Key, string Sheet, string Caption, CGRect Rect);
    internal PluginWindow Definition { get; }
    internal Icon[] Buttons { get; }
    internal CGRect[] WellsToDraw { get; }
    internal CGRect[] Rows { get; }
    internal CGRect PersonalityArea => new(this["traits"].X + 1, Rows[0].Y - 7, this["traits"].Width - 5, Rows[^1].MaxY - Rows[0].Y + 7);
    internal CGRect[] Portraits { get; }
    internal IReadOnlyDictionary<string, PluginControl> Controls { get; }
    private readonly Dictionary<string, CGRect> _areas;
    internal CGRect this[string id] => _areas[id];

    internal HouseholdCreationLayout(PluginWindow definition)
    {
        Definition = definition;
        var frames = definition.Arrange().Controls;
        static CGRect Bounds(PluginControlFrame f) => new(f.X, f.Y, f.Width, f.Height);
        Controls = frames.ToDictionary(f => f.Control.Id!, f => f.Control, StringComparer.Ordinal);
        _areas = frames.ToDictionary(f => f.Control.Id!, Bounds, StringComparer.Ordinal);
        Rows = frames.Where(f => f.Control.Kind == "personality").Select(Bounds).ToArray();
        Portraits = frames.Where(f => f.Control.Kind == "framedPortrait").Select(Bounds).ToArray();
        WellsToDraw = frames.Where(f => f.Control.Kind is "well" or "previewWell" or "nameField").Select(Bounds).ToArray();
        Buttons = frames.Where(f => f.Control.Kind == "icon").Select(f =>
        {
            var c = f.Control;
            string key = PluginSelectorFrame.IsAgeRow(c.Shape) ? c.Id! : c.Shape ?? c.Id switch
            {
                "prevbody" => "previousBody", "nextbody" => "nextBody",
                "prevhead" => "previousHead", "nexthead" => "nextHead",
                _ => c.Id!
            };
            return new Icon(key, c.Direction ?? c.Shape ?? key, c.Text!, Bounds(f));
        }).ToArray();
    }

    private static PluginControl At(PluginControl control, CGRect r) =>
        control.At((int)r.X, (int)r.Y, (int)r.Width, control.Kind == "nameField" ? null : (int)r.Height);

    private static PluginControl[] Common(bool family) =>
    [
        Label("heading", family ? "CREATE A FAMILY" : "CREATE A SIM", 16, "center", "top").At(0, 6, 800, 32),
        Label("prompt", family ? "Enter Last Name:" : "Enter First Name:", 12, "right").At(10, 43, 245, 43),
        At(NameField("name"), Wells.Name),
        Button("done", "Done", ButtonSize.Large).At(100, 529),
        Button("cancel", "Cancel", ButtonSize.Large).At(500, 529),
        Label("error", "", 10, vertical: "top", binding: "error").At(family ? 92 : 30, family ? 462 : 398, 680, 18)
    ];

    private static PluginWindow CreateSim(PluginCreationAgeButton? extra = null)
    {
        List<PluginControl> items =
        [
            .. Common(false),
            At(Well("traits"), Wells.Traits),
            At(Well("remaining"), Wells.Remaining),
            At(Well("bio"), Wells.Biography),
            At(PreviewWell("preview"), Wells.Preview),
            extra?.ToddlerLabel is { } toddler
                ? SelectorGroup(Selector("toddler", toddler, "toddler", "age"), Selector("child", "Child", "ageChild", "age"),
                    Selector("adult", "Adult", "ageAdult", "age"), Selector(extra.Key, extra.Label, "ageExtra", "age")).At(396, 101, 160)
                : extra != null
                ? SelectorGroup(Selector("child", "Child", "ageChild", "age"),
                    Selector("adult", "Adult", "ageAdult", "age"), Selector(extra.Key, extra.Label, "ageExtra", "age")).At(396, 101, 160)
                : SelectorGroup(Selector("adult", "Adult", "adult", "age"),
                    Selector("child", "Child", "child", "age")).At(406, 101, 148),
            SelectorGroup(
                Selector("female", "Female", "female", "gender"), Selector("male", "Male", "male", "gender"),
                Selector("dark", "Dark", "dark", "skin"), Selector("medium", "Medium", "medium", "skin"),
                Selector("light", "Light", "light", "skin")).At(396, 202, 160),
            Arrow("prevbody", "Previous Clothes", "left").At(580, 291),
            Arrow("nextbody", "Next Clothes", "right").At(729, 291),
            Arrow("prevhead", "Previous Head", "left").At(597, 160),
            Arrow("nexthead", "Next Head", "right").At(714, 160),
            Label("personality", "PERSONALITY", 12, "center", "bottom").At(98, 88, 200, 26),
            PointPool("points").At(Meters.PoolX, Meters.PoolY),
            Label("zodiac", "", 12, "center", binding: "zodiac").At(129, 290, 120, 20),
            Label("biotitle", "BIO", 10, vertical: "bottom", binding: "biotitle").At(22, 403, 756, 19),
            Label("biography", "", "biography").At(22, 425, 761, 96)
        ];
        for (int i = 0; i < Traits.Length; i++)
        {
            int y = Meters.TraitY + i * Meters.RowPitch;
            items.Add(Label($"trait{i}", Traits[i], 14, "right").At(90, y, Meters.TraitX - 102, PointHeight));
            items.Add(PersonalityMeter($"meter{i}", $"meter{i}").At(Meters.TraitX, y));
        }
        return Screen(extra != null ? "createsim-ages" : "createsim", "Create a Sim", items.ToArray());
    }

    private static PluginWindow CreateFamily()
    {
        List<PluginControl> items =
        [
            .. Common(true),
            At(Well("members"), Wells.Family),
            SelectorGroup(Selector("add", "Add a New Sim", "addPerson"),
                Selector("delete", "Delete Sim", "deletePerson"), Selector("edit", "Edit Sim", "editPerson")).At(593, 103, 150)
        ];
        for (int i = 0; i < 8; i++)
        {
            int x = 111 + i % 4 * 120, y = 121 + i / 4 * 140;
            items.Add(FramedPortrait($"member{i}", $"member{i}").At(x + 20, y + 14));
            items.Add(Label($"caption{i}", "", 10, "center", "top", $"caption{i}").At(x, y + 69, 85, 36));
        }
        return Screen("createfamily", "Create a Family", items.ToArray());
    }
}
