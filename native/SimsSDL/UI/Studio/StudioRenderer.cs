using SimsNative.Plugins;
using static SimsNative.Plugins.PlumbobUI;

namespace SimsSDL.UI;

internal sealed class StudioRenderer(GameContent content)
{
    internal sealed record Request(JsonElement Window, Dictionary<string, string> Values, float Scale, bool Sharp, string? Hover, bool Docked = false,
        string? Open = null, Dictionary<string, int>? Offsets = null, string? Pressed = null, string? Editing = null, int Anchor = 0, int Caret = 0, bool Arrange = false);
    internal sealed record Control(string Id, string Kind, string Label, double X, double Y, double Width, double Height, string? Binding = null,
        string? Owner = null, string? Value = null, int? ScrollTo = null, string? Clip = null, int? Maximum = null, double? Travel = null, int? Minimum = null);
    internal sealed record Placement(JsonElement Window, int Width, int MaxHeight)
    {
        public IReadOnlyDictionary<string, PluginButtonMetrics> ButtonSizes { get; } =
            Enum.GetValues<ButtonSize>().ToDictionary(size => size.ToString().ToLowerInvariant(), ButtonMetrics);
    }
    internal sealed record Preview(byte[] Png, double Width, double Height, List<Control> Controls)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public Placement? Placement { get; init; }
    }

    private static readonly string[] SampleFaces = [@"People\gardener.iff", @"People\MailCarrierF1.iff", @"People\Firefighter.iff"];
    private readonly Dictionary<string, OriginalGameplayOverlay.Image> _samples = new();
    private readonly OriginalUIStrings _strings = new(content);
    private readonly SimsBitmapFont _font = new(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));

    internal object Examples()
    {
        var device = new UIDevice();
        var sound = new OriginalSoundOptionsOverlay(content, _font, device, _strings);
        var help = new OriginalHelpOverlay(content, _font, device, _strings);
        var budget = new OriginalBudgetReportOverlay(content, _font, device, _strings);
        var chooser = new GenericSimsCallChooserOverlay(
            [new(1, 1, "Gardener", null, ""), new(2, 2, "Mail Carrier", null, ""), new(3, 3, "Firefighter", null, "")],
            _font, device, content, _strings);
        PluginWindow Outfit(bool pet) =>
            new OriginalOutfitPickerOverlay("studio", pet, ["first", "second"], content, _font, device, _strings).Layout.Definition();
        static Dictionary<string, string> PanelValues(string mode, string selected)
        {
            var result = new Dictionary<string, string> { [selected] = "selected" };
            result[mode == "camera" ? "camera" : "mode." + mode] = "selected";
            foreach (var speed in OriginalSpeedControl.All) result["speed" + speed.Speed] = "disabled";
            return result;
        }
        var items = new (string Category, string Name, PluginWindow Window, object Values)[]
        {
            ("Game screens", "Create a Sim", HouseholdCreationLayout.Sim.Definition,
                new { name = "Ann", age = "adult", skin = "medium", gender = "female", meter0 = "3", meter1 = "2",
                    meter2 = "5", meter3 = "3", meter4 = "4", points = "8", biotitle = "Bio for Ann" }),
            ("Game screens", "Budget report", budget.Layout(new([0, -250, 0, 20, 0, 0, 0, 0], [0, -500, 0, 40, 0, 0, 0, 0], 3, 23000), 1200).Definition(), new {}),
            ("Game screens", "Choose a Sim", chooser.Layout(new(800, 600)).Definition(),
                new Dictionary<string, string> { ["name0"] = "Gardener", ["name1"] = "Mail Carrier", ["name2"] = "Firefighter", ["face0.state"] = "selected" }),
            ("Game screens", "Create a Family", HouseholdCreationLayout.Family.Definition,
                new { name = "Newbie", caption0 = "Bob", caption1 = "Betty",
                    member2 = "", member3 = "", member4 = "", member5 = "", member6 = "", member7 = "" }),
            ("Game screens", "Credits", OriginalCreditsOverlay.Arrange(_strings.OkButton(), new(MinimumButtonWidth, ButtonHeight)).Definition(),
                new { credits = "Plumbob Engine" }),
            ("Game screens", "Help", help.Layout.Definition(), new { topics = "topic0", detail = _strings.HelpTopics.FirstOrDefault().Text ?? "" }),
            ("Game screens", "Outfit picker", Outfit(false), new {}),
            ("Game screens", "Pet picker", Outfit(true), new {}),
            ("Game screens", "Select a Family", OriginalFamilyPickerLayout.Definition(44,
                FamilyOption("bachelor", "Bachelor", "michael"),
                FamilyOption("roomies", "Roomies", "chris", "melissa"),
                FamilyOption("pleasant", "Pleasant", "jeff", "diane", "daniel", "jennifer"),
                FamilyOption("newbie", "Newbie", "bob", "betty"),
                FamilyOption("goth", "Goth", "bella", "mortimer", "cassandra"),
                FamilyOption("mashuga", "Mashuga", "frankie", "sylvia")),
                new { household = "roomies", create = "enabled", selection = "enabled" }),
            ("Game screens", "Sound Options", sound.Layout.Definition(),
                new { fx = "8", music = "5", vox = "7", fxvalue = "8/10", musicvalue = "5/10", voxvalue = "7/10" }),
            ("Gameplay", "Live Mode", new OriginalGameplayOverlay(content, _font, device, _strings).Definition(),
                new Dictionary<string, string>
                {
                    ["mode.live"] = "selected", ["speed1"] = "selected", ["tab.mood"] = "selected",
                    ["sim0.state"] = "selected", ["sim3"] = "", ["sim4"] = "", ["sim5"] = "", ["sim6"] = "", ["sim7"] = "",
                    ["need0"] = "70", ["need1"] = "-35", ["need2"] = "80", ["need3"] = "15",
                    ["need4"] = "19", ["need5"] = "60", ["need6"] = "-15", ["need7"] = "90"
                }),
            ("Gameplay", "Buy Mode", new OriginalBuyOverlay(content, _font, device, _strings).Definition(),
                PanelValues("buy", "category.seating")),
            ("Gameplay", "Build Mode", new OriginalBuildOverlay(content, device, _font, _strings).Definition(),
                PanelValues("build", "tool.wallpaper")),
            ("Gameplay", "Options", new OriginalOptionsPanelOverlay(content, device, _strings, _font).Definition(sound),
                new Dictionary<string, string>(PanelValues("options", "option.sound")) { ["fx"] = "8", ["music"] = "5", ["vox"] = "7" }),
            ("Gameplay", "Camera", new OriginalCameraOverlay(content, device, _strings).Definition(),
                new Dictionary<string, string>(PanelValues("camera", "camframemed"))
                {
                    ["camqualhigh"] = "selected", ["camframecust"] = "disabled"
                }),
            ("Layouts", "Blank window", Window("blank", "New Window", 360) with { ContentHeight = 180 }, new {}),
            ("Layouts", "Button sizes", Window("buttons", "Button Sizes", 368,
                Button("back", "Back", ButtonSize.Compact).At(122, 4),
                Label("small", "Compact").At(12, 12, 100),
                Label("normal", "Standard").At(12, 78, 100),
                Button("ok", "OK", ButtonSize.Standard).At(122, 70),
                Label("big", "Large").At(12, 158, 100),
                Button("done", "Done", ButtonSize.Large).At(122, 136)), new {}),
            ("Layouts", "Form controls", Window("controls", "Household Budget", 320,
                Label("question", "What would you like to save for?"), Input("goal", "A new sofa"),
                Row(Label("amount", "Monthly savings"), Slider("savings")),
                Meter("progress"), Checkbox("notify", "Tell me when I can afford it"), Rule("line"),
                Row(Button("reset", "Reset"), Button("save", "Save"))),
                new { goal = "A new sofa", savings = "42", progress = "65", notify = "true" }),
            ("Layouts", "Free placement", Window("place", "Household Budget", 356,
                Well("tray").At(0, 0, 324, 76),
                Deboss(Icon("home", "Household", "UIGraphics/CPanel/Buttons/House.bmp", 27, 30)).At(18, 22),
                Label("goal", "A new sofa").At(62, 12, 168),
                Label("amount", "§320").At(258, 12, 54),
                Meter("progress").At(61, 37, 245),
                Checkbox("notify", "Show in Live Mode").At(3, 92, 178),
                Button("edit", "Edit Goal").At(202, 84, 122)),
                new { progress = "65", notify = "true" }),
            ("Layouts", "Grid layout", Window("grid", "Room Preferences", 352,
                Well("rooms", Grid(2, Checkbox("kitchen", "Kitchen"), Checkbox("living", "Living Room"),
                    Checkbox("bedroom", "Bedroom"), Checkbox("study", "Study"),
                    Checkbox("dining", "Dining Room"), Checkbox("outside", "Outside"))),
                Grid(2, Button("all", "Select All"), Button("clear", "Clear All"))),
                new { kitchen = "true", living = "true", outside = "true" }),
            ("Dialogs", "Confirmation", Confirmation("save", "Save", "Do you want to save the game?", true), new {}),
            ("Dialogs", "Custom choices", Choice("outing", "A Day Out", "Where would you like to go this afternoon?",
                Answer("park", "The park"), Answer("shops", "Shopping"), new("cancel")), new {}),
            ("Dialogs", "Edit Biography", Biography("story", "Rose moved to the neighborhood with a piano, a cat and just enough money for a front door.\n\nShe still has to save up for the rest of the house.", "bio"), new {}),
            ("Dialogs", "Notice", Notice("notice", "Photo Album", "Choose a photo to edit its caption."), new {}),
            ("Dialogs", "Portrait notice", Notice("portrait", "A New Friend", "You can call your new friend from any phone at home.")
                with { PortraitBinding = "friend" }, new {}),
            ("Dialogs", "Text entry", TextEntry("album", "Photo Album", "Name your album", "Family Photos", includeCancel: true), new {}),
            ("Books", "Child spellbook", Spellbook("childspellbook", "Goth", child: true), new {}),
            ("Books", "Cookbook", Cookbook("cookbook", "Newbie"), new {}),
            ("Books", "Custom recipes", Cookbook("recipes", "Newbie", [
                new("Honey Biscuits", "Rub the butter into the baking mix. Stir in the honey and bake until golden.", [11, 27, 1], "oven"),
                new("Elderberry Fizz", "Crush the fruit together and sweeten to taste.", [26, 2, 25], "nectarPress")
            ]), new {}),
            ("Books", "Phonebook", PhoneBook("phonebook", "Mortimer",
                new PluginPhoneFamily("Newbie", new("bob", "Bob"), new("betty", "Betty")),
                new PluginPhoneFamily("Roomies", new("chris", "Chris"), new("melissa", "Melissa")),
                new PluginPhoneFamily("Pleasant", new("jeff", "Jeff"), new("diane", "Diane"),
                    new("daniel", "Daniel"), new("jennifer", "Jennifer"))), new {}),
            ("Books", "Spellbook", Spellbook("spellbook", "Goth"), new {}),
            ("HUD", "Inventory", Window("inventory", "Inventory", 264,
                Inventory("items", InventoryItem("honey", "Honey", new(7, "TokensMagic.iff", 2000), 3),
                    InventoryItem("grapes", "Grapes", new(7, "TokensMagic.iff", 2001), 12),
                    InventoryItem("dust", "Pixie Dust", new(7, "TokensMagic.iff", 2002)),
                    InventoryItem("garlic", "Garlic", new(7, "TokensMagic.iff", 2003), 4),
                    InventoryItem("caps", "Toadstools", new(7, "TokensMagic.iff", 2006), 7),
                    InventoryItem("thread", "Golden Thread", new(7, "TokensMagic.iff", 2012), 2),
                    InventoryItem("beans", "Magic Beans", new(7, "TokensMagic.iff", 2014), 3),
                    InventoryItem("rose", "Black Roses", new(7, "TokensMagic.iff", 2023)))), new { items = "grapes" }),
            ("HUD", "Inventory filters", Window("invfilters", "Inventory", 168,
                SelectorGroup(Selector("magic", "Magic Items", "invMagic", "filter"),
                    Selector("ingredients", "Ingredients", "invIngredients", "filter"),
                    Selector("other", "Other Items", "invOther", "filter"))), new { filter = "other" }),
            ("HUD", "Needs monitor", Hud("needs", "Needs", 192,
                Row(Icon("mood", "View needs", "UIGraphics/CPanel/Buttons/Mood.bmp", 32, 39),
                    Column(Row(Label("food", "Hunger"), Need("hunger")),
                        Row(Label("rest", "Energy"), Need("energy"))))),
                new { hunger = "64", energy = "-55" }),
            ("HUD", "Relationship filters", Window("relfilters", "Relationships", 168,
                SelectorGroup(Selector("family", "Family", "relFamily", "filter"),
                    Selector("friends", "Friends", "relFriends", "filter"),
                    Selector("famous", "Famous", "relFamous", "filter"),
                    Selector("all", "All", "relAll", "filter"))), new { filter = "all" }),
            ("HUD", "Savings tracker", Hud("tracker", "Savings", 214,
                Row(Icon("edit", "Set savings goal", "UIGraphics/CPanel/Buttons/Job.bmp", 27, 30),
                    Column(Label("name", "A new sofa", "name") with { Height = 14 },
                        Row(Need("progress", 0, 100), Label("price", "", "price") with { Height = 14 })))),
                new { name = "A new sofa", price = "§1,200 left", progress = "68" }),
            ("HUD", "Shortcut bar", Hud("tools", "Shortcuts", 214,
                Row(Deboss(Icon("edit", "Set savings goal", "UIGraphics/CPanel/Buttons/House.bmp", 27, 30)),
                    Deboss(Icon("check", "Check progress", "UIGraphics/CPanel/Buttons/Job.bmp", 27, 30)),
                    Deboss(Icon("pin", "Track savings", "UIGraphics/CPanel/Buttons/Gift.bmp", 27, 30)),
                    Checkbox("funds", "Show funds"))), new { funds = "true" }),
            ("Sim controls", "Age, skin and gender", Window("appearance", "Create a Sim", 202,
                SelectorGroup(Selector("child", "Child", "child", "age"), Selector("adult", "Adult", "adult", "age"),
                    Selector("light", "Light", "light", "skin"), Selector("medium", "Medium", "medium", "skin"),
                    Selector("dark", "Dark", "dark", "skin"), Selector("male", "Male", "male", "gender"),
                    Selector("female", "Female", "female", "gender"))),
                new { age = "adult", skin = "light", gender = "female" }),
            ("Sim controls", "Appearance arrows", Window("looks", "Choose a style", 192,
                Row(Arrow("previous", "Previous style", "left", "arrows"), Label("style", "Everyday clothing", "style"),
                    Arrow("next", "Next style", "right", "arrows"))), new { style = "Everyday clothing", arrows = "enabled" }),
            ("Sim controls", "Biography field", Window("biopanel", "Biography", 380,
                Well("paper", Label("story", "", "bio"))),
                new { bio = "Rose moved to the neighborhood with a piano, a cat and just enough money for a front door. She still has to save up for the rest of the house." }),
            ("Sim controls", "Done and Cancel", Window("creationbuttons", "Create a Family", 438,
                Row(Button("done", "Done", ButtonSize.Large), Button("cancel", "Cancel", ButtonSize.Large))),
                new { done = "enabled", cancel = "enabled" }),
            ("Sim controls", "Name fields", Window("names", "Create a Sim", 316,
                Label("firstlabel", "First name"), NameField("first", "First name"),
                Label("lastlabel", "Last name"), NameField("last", "Last name")),
                new { first = "Bella", last = "Goth" }),
            ("Sim controls", "Personality", Window("traits", "Personality", 257,
                Well("traitsbox",
                    Row(Label("tidy", "Neat"), PersonalityMeter("neat", "neat")),
                    Row(Label("social", "Outgoing"), PersonalityMeter("outgoing", "outgoing")),
                    Row(Label("energy", "Active"), PersonalityMeter("active", "active")),
                    Row(Label("fun", "Playful"), PersonalityMeter("playful", "playful")),
                    Row(Label("kind", "Nice"), PersonalityMeter("nice", "nice")),
                    Label("left", "Points remaining") with { Height = 23 }),
                Well("tray", PointPool("remaining")) with { Width = 175 }) with { Gap = 7 },
                new { neat = "5", outgoing = "3", active = "6", playful = "1", nice = "2", remaining = "8" }),
            ("Sim controls", "Portrait frames", Window("portraits", "Services", 179,
                Row(FramedPortrait("gardener", "gardener"), FramedPortrait("mail", "mail"), FramedPortrait("fire", "fire"))),
                new Dictionary<string, string> { ["gardener.state"] = "selected", ["fire.state"] = "disabled" }),
            ("Sim controls", "Preview well", Window("preview", "Choose a Sim", 223,
                PreviewWell("stage", Row(FramedPortrait("gardener", "gardener"), FramedPortrait("mail", "mail"),
                    FramedPortrait("fire", "fire")))),
                new Dictionary<string, string> { ["mail.state"] = "selected" }),
            ("Families", "Family editing buttons", Window("family", "Create a Family", 192,
                SelectorGroup(Selector("add", "Add a new Sim", "addPerson", "create"),
                    Selector("delete", "Delete selected Sim", "deletePerson", "member"),
                    Selector("edit", "Edit selected Sim", "editPerson", "member"))),
                new { create = "enabled", member = "enabled" }),
            ("Families", "Family list", Window("familylist", "Select a Family", 412,
                FamilyList("household", 3, FamilyOption("bachelor", "Bachelor", "michael"),
                    FamilyOption("roomies", "Roomies", "chris", "melissa"),
                    FamilyOption("pleasant", "Pleasant", "jeff", "diane", "daniel", "jennifer"),
                    FamilyOption("newbie", "Newbie", "bob", "betty"),
                    FamilyOption("goth", "Goth", "bella", "mortimer", "cassandra"))),
                new { household = "roomies" }),
            ("Families", "Family rows", Window("familyrows", "Select a Family", 380,
                FamilyRow("roomies", "Roomies", "household", "chris", "melissa"),
                FamilyRow("pleasant", "Pleasant", "household", "jeff", "diane", "daniel", "jennifer")) with { Gap = 0 },
                new { household = "pleasant" }),
            ("Families", "Move-in buttons", Window("familypicker", "Select a Family", 380,
                SelectorGroup(Selector("add", "Create New Family", "addFamily", "create"),
                    Selector("delete", "Delete Family", "deleteFamily", "selection"),
                    Selector("move", "Move In Family", "moveIn", "selection"))),
                new { create = "enabled", selection = "enabled" }),
            ("Mod examples", "Genie wishes", Choice("wish", new PluginDialogResource(1, "GenieLantern.iff", 1),
                Answer("money", 2), Answer("love", 3)), new {}),
            ("Mod examples", "Old Town Shuttle", Notice("ride", new PluginDialogResource(5, "NeighborhoodPhonePlugin.iff", 3, 4, 5000)), new {}),
            ("Mod examples", "Pet adoption", Choice("adopt", new PluginDialogResource(5, "DisplayFloorPetPen.iff", 9),
                Answer("male", 10), Answer("female", 11), new("cancel")), new {}),
            ("Mod examples", "Pet guide", Window("guide", "Bringing a Pet Home", 318,
                Label("advice", "", "advice"), Rule("divider"),
                Row(Checkbox("ready", "I have everything my pet needs"),
                    Button("details", "Show details") with { Width = 124, Binding = "caption" })),
                new { advice = "Choose a quiet corner for a pet bed and leave room for a food bowl. A cat will also need a litter box and a scratching post. Remember to set aside time to play together!", ready = "true", caption = "Hide details" }),
            ("Mod examples", "Pet name", TextEntry("pet", new PluginDialogResource(5, "DisplayFloorPetPen.iff", 3), "Rex"), new {}),
            ("Mod examples", "Selection controls", Window("plans", "Savings Goal", 338,
                Row(Column(Label("goal", "Save for"), SelectList("name", 108,
                        Option("sofa", "A new sofa"), Option("piano", "A piano"), Option("tv", "A bigger TV"),
                        Option("stereo", "A stereo"), Option("tub", "A hot tub"), Option("pool", "A swimming pool"),
                        Option("trip", "A vacation"), Option("house", "A new house"))),
                    Column(Label("price", "Target amount"), Dropdown("amount",
                            Option("5", "§500"), Option("10", "§1,000"), Option("25", "§2,500"), Option("50", "§5,000")),
                        Rule("divider"), Label("tracker", "Show in tracker"),
                        Radio("funds", Option("false", "Still to save"), Option("true", "Household funds"))))),
                new { name = "piano", amount = "25", funds = "false" }),
            ("Mod examples", "Shuttle pickup", Confirmation("pickup", new PluginDialogResource(5, "NeighborhoodPhonePlugin.iff", 5, 4, 5000)), new {})
        };
        return items.Select(i => new
        {
            category = i.Category, name = i.Name,
            window = JsonSerializer.Deserialize<JsonElement>(i.Window.ToJson()), values = i.Values,
            topics = i.Window.Id == "help" ? _strings.HelpTopics.Select(t => t.Text).ToArray() : null
        });
    }

    internal Preview Render(Request request)
    {
        if (request.Scale is < 1 or > 4 || !float.IsFinite(request.Scale) || request.Values is not { Count: <= 128 }
            || request.Values.Any(p => p.Value is not { Length: <= 4096 }))
            throw new ContentError("Choose a scale from 1 to 4 and supply string values up to 4096 characters.");
        var panel = PanelDescription.FromJson(request.Window.GetRawText());
        panel.Validate();
        bool original = SimsBitmapFont.SharpTextEnabled;
        try
        {
            SimsBitmapFont.SharpTextEnabled = request.Sharp;
            return Draw(panel, request);
        }
        finally { SimsBitmapFont.SharpTextEnabled = original; }
    }

    private Preview Draw(PanelDescription panel, Request request)
    {
        var canvas = new CGSize(PanelDescription.LogicalWidth, PanelDescription.LogicalHeight);
        float scale = request.Scale;
        var pixels = new Vector2((float)canvas.Width, (float)canvas.Height) * scale;
        var draws = new List<UIDraw>();
        var controls = new List<Control>();
        CGRect frame;
        Placement? placement = null;
        if (panel.NativeDialog is { } spec)
        {
            var dialog = content.CreatePluginDialog(panel, request.Values, _strings, _font, new());
            dialog.Prepare(new CGSize(pixels.X, pixels.Y), scale);
            frame = dialog.Rect;
            if (spec.Book != null)
            {
                dialog.MoveBookSelection(Math.Clamp(request.Offsets?.GetValueOrDefault("entry") ?? 0, 0, 127));
                dialog.Prepare(new CGSize(pixels.X, pixels.Y), scale);
                if (dialog.BookDetailMaximum > 0)
                {
                    dialog.ScrollMessage(Math.Clamp(request.Offsets?.GetValueOrDefault("detail") ?? 0, 0, dialog.BookDetailMaximum));
                    var bar = dialog.BookDetailBar;
                    var area = dialog.BookDetailRect;
                    int first = dialog.BookDetailFirst, max = dialog.BookDetailMaximum;
                    const double h = ClassicScrollbar.ScrollbarButtonHeight;
                    controls.Add(new("description", "detail", "Description", area.X - frame.X, area.Y - frame.Y,
                        area.Width, area.Height, Owner: "detail"));
                    AddTrack("detail", bar, first, max, dialog.BookDetailLines, h);
                    void Arrow(string id, string label, double top, int step)
                    {
                        controls.Add(new(id, "scroll", label, bar.X - frame.X, top - frame.Y,
                            bar.Width, h, Owner: "detail", ScrollTo: Math.Clamp(first + step, 0, max)));
                        if (request.Hover == id) dialog.Hover(new(bar.MidX, top + h / 2), 1);
                    }
                    Arrow("up", "Scroll up", bar.MinY, -1);
                    Arrow("down", "Scroll down", bar.MaxY - h, 1);
                }
                void BookTarget(string id, string label, CGRect r, int entry, bool page = false)
                {
                    controls.Add(new(id, page ? "page" : "recipe", label, r.X - frame.X, r.Y - frame.Y,
                        r.Width, r.Height, Owner: "entry", ScrollTo: entry));
                    if (request.Hover != id) return;
                    var point = new CGPoint(page ? r.MidX : r.X + 12, r.MidY);
                    dialog.Hover(point, 1);
                    if (page && request.Pressed == id) dialog.BeginButtonPress(point, 1);
                }
                foreach (var row in dialog.BookRows)
                {
                    BookTarget($"row/{row.Index}", row.Title, row.Rect, row.Index);
                    for (int i = 0; i < row.Ingredients.Count; i++)
                    {
                        var slot = row.Ingredients[i];
                        BookTarget($"ingredient/{row.Index}/{i}", $"{slot.Name} ({slot.Id})", slot.Rect, row.Index);
                    }
                }
                if (dialog.CanBookBack) BookTarget("back", dialog.BookBackText, dialog.BookBackRect, (dialog.BookPage - 1) * 4, true);
                if (dialog.CanBookNext) BookTarget("next", dialog.BookNextText, dialog.BookNextRect, (dialog.BookPage + 1) * 4, true);
            }
            if (spec.PhoneBook is { } phone)
            {
                int Offset(string key) => Math.Clamp(request.Offsets?.GetValueOrDefault(key) ?? 0, 0, 255);
                dialog.MovePhoneBookFamily(Offset("family"));
                dialog.MovePhoneBookSelection(Offset("contact"));
                void Scroll(string key, int first, CGRect area)
                {
                    if (request.Offsets?.ContainsKey(key) == true)
                        dialog.ScrollPhoneBook(first - Offset(key), new(area.MidX, area.MidY), 1);
                }
                Scroll("left", dialog.FirstFamily, dialog.PhoneBookFamilyRect);
                Scroll("right", dialog.FirstContact, dialog.PhoneBookContactRect);
                dialog.Prepare(new CGSize(pixels.X, pixels.Y), scale);
                void Column(string owner, string bar, CGRect area, int first, string[] names,
                    IReadOnlyList<(OriginalDialogOverlay.Image Image, CGRect Rect, bool Selected)> rows)
                {
                    void Target(string key, int index, string label, CGRect r)
                    {
                        string id = $"{key}/{index}";
                        controls.Add(new(id, key == bar ? "scroll" : "phoneRow", label, r.X - frame.X, r.Y - frame.Y,
                            r.Width, r.Height, Binding: key, Owner: bar, ScrollTo: index));
                        if (request.Hover == id) dialog.Hover(new(r.MidX, r.MidY), 1);
                    }
                    for (int i = 0; i < rows.Count; i++)
                        Target(owner, first + i, names[first + i], rows[i].Rect);
                    int max = names.Length - OriginalDialogOverlay.PhoneBookVisibleRows;
                    if (max <= 0) return;
                    const double w = ClassicScrollbar.ScrollbarWidth, h = ClassicScrollbar.ScrollbarButtonHeight;
                    AddTrack(bar, new(area.MaxX - w, area.Y, w, area.Height), first, max, OriginalDialogOverlay.PhoneBookVisibleRows, h);
                    if (first > 0) Target(bar, first - 1, "Scroll up", new(area.MaxX - w, area.Y, w, h));
                    if (first < max) Target(bar, first + 1, "Scroll down", new(area.MaxX - w, area.MaxY - h, w, h));
                }
                Column("family", "left", dialog.PhoneBookFamilyRect, dialog.FirstFamily,
                    phone.Families.Select(f => f.Name).ToArray(), dialog.PhoneBookFamilyRows);
                Column("contact", "right", dialog.PhoneBookContactRect, dialog.FirstContact,
                    phone.Families.ElementAtOrDefault(dialog.PhoneBookFamilyIndex)?.Contacts.Select(c => c.Name).ToArray() ?? [],
                    dialog.PhoneBookContactRows);
            }
            if (spec.Biography is { } bio) Add("biography", "biography", dialog.Text, dialog.InputRect, bio.TextBinding);
            if (spec.TextEntry is not null) Add("input", "input", dialog.Text, dialog.InputRect, spec.TextEntry.TextBinding);
            for (int i = 0; i < dialog.ButtonRects.Count; i++)
            {
                var rect = dialog.ButtonRects[i];
                string id = spec.Choice?.Buttons[i].Action ?? spec.Dialog switch
                {
                    PluginTextEntry or PluginBiography => i == 0 ? "submit" : "cancel",
                    PluginPhoneBook => i == 0 ? "call" : "cancel",
                    PluginConfirmation => i == 0 ? "yes" : i == 1 ? "no" : "cancel",
                    _ => "ok"
                };
                Add(id, "button", dialog.Dialog.Buttons[i].Label, rect);
                if (request.Hover == id)
                {
                    dialog.Hover(new(rect.MidX, rect.MidY), 1);
                    if (request.Pressed == id) dialog.BeginButtonPress(new(rect.MidX, rect.MidY), 1);
                }
            }
            LiveUI.DrawDialog(dialog, pixels, scale, draws);
        }
        else
        {
            var values = new Dictionary<string, string>(request.Values, StringComparer.Ordinal);
            int sample = 0;
            void SamplePortrait(string binding, bool thumbnail = false)
            {
                string file = SampleFaces[sample++ % SampleFaces.Length];
                string key = thumbnail ? "small-" + file : file;
                if (!_samples.TryGetValue(key, out var image))
                {
                    var person = content.ReadDialogObject(0, file);
                    var chunk = (thumbnail ? person.Find(SimsEngine.Formats.ResourceType.Bmp, 2004) : null)
                        ?? person.Find(SimsEngine.Formats.ResourceType.Bmp, 2002)
                        ?? throw new ContentError($"Missing portrait in {file}");
                    var face = new SimsBitmap(chunk.Data.ToArray());
                    _samples[key] = image = OriginalGameplayOverlay.CreateImage(new(), face.Width, face.Height, face.Rgba, magenta: true);
                }
                values[binding] = (image.Size.Width == image.Size.Height ? "1:" : "3:") + key;
            }
            foreach (var e in panel.Elements)
            {
                if (e.Kind == PanelDescription.Kind.FramedPortrait && values.GetValueOrDefault(e.Binding!) != "") SamplePortrait(e.Binding!);
                if (e.Kind == PanelDescription.Kind.FamilyList)
                    foreach (var option in e.Options!)
                        foreach (var member in option.Members!) SamplePortrait(member, thumbnail: true);
                if (e.Members != null)
                    foreach (var binding in e.Members) SamplePortrait(binding, thumbnail: true);
            }
            var overlay = new OriginalPluginPanelOverlay("studio", panel, content, _font, new(), _strings.OkButton(),
                loadSessionImage: file => _samples.TryGetValue(file, out var face) ? face : null);
            overlay.Update(values);
            overlay.Docked = panel.Hud && request.Docked && overlay.PanelRect(canvas).Height <= 90;
            frame = overlay.PanelRect(canvas);
            if (overlay.Docked)
            {
                var sheet = new SimsBitmap(content.Read("UIGraphics/cpanel/Backgrounds/PanelBack.bmp"));
                var back = request.Sharp
                    ? SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderLivePanelBack(sheet.Width, 100, scale: 3))
                    : OriginalGameplayOverlay.CreateImage(new(), sheet.Width, sheet.Height, sheet.Rgba);
                draws.Add(new(back.Texture, new Vector4((float)(canvas.Width - back.Size.Width),
                    (float)canvas.Height - 100, (float)back.Size.Width, 100) * scale));
            }
            if (request.Arrange && panel.Window is { } window)
                placement = Arrange(window, overlay, canvas, frame, controls);
            var open = placement != null ? null : panel.Elements.FirstOrDefault(e => e.Kind == PanelDescription.Kind.Dropdown && e.Id == request.Open);
            if (open != null)
            {
                var field = overlay.ElementRect(open, canvas);
                overlay.BeginInput(new(field.MidX, field.MidY), canvas);
                var menu = overlay.ChoiceLayout(open, canvas).Area;
                double y = Math.Min(frame.Y, menu.Y);
                frame = new(frame.X, y, frame.Width, Math.Max(frame.MaxY, menu.MaxY) - y);
            }
            foreach (var e in panel.Elements)
            {
                if (placement != null) break;
                if (e.Kind is PanelDescription.Kind.Well or PanelDescription.Kind.PreviewWell || open != null && open != e) continue;
                var rect = overlay.ElementRect(e, canvas);
                if (e.Options != null)
                {
                    if (request.Offsets?.TryGetValue(e.Id, out int first) == true)
                        overlay.SetFirst(e, overlay.ChoiceLayout(e, canvas), first);
                    int n = 0;
                    foreach (var target in overlay.ChoiceTargets(e, canvas))
                    {
                        var r = target.Rect;
                        string id = $"{e.Id}/{n++}";
                        string kind = target.ScrollTo != null ? "scroll" : target.Value != null ? "option" : "dropdown";
                        if (e.Kind == PanelDescription.Kind.Inventory && target.ScrollTo is int offset)
                            kind = offset > overlay.ChoiceLayout(e, canvas).First ? "nextPage" : "prevPage";
                        controls.Add(new(id, kind, target.Text, r.X - frame.X, r.Y - frame.Y, r.Width, r.Height,
                            e.Binding, e.Id, target.Value, target.ScrollTo));
                        if (request.Hover == id) overlay.Hover(new(r.MidX, r.MidY), canvas, 1);
                    }
                    if (e.Kind == PanelDescription.Kind.FamilyList && overlay.ChoiceLayout(e, canvas) is { Maximum: > 0 } view)
                        AddTrack(e.Id, view.Bar, view.First, view.Maximum, view.Count, view.ButtonHeight);
                    continue;
                }
                string text = e.Kind == PanelDescription.Kind.Checkbox ? e.Text ?? "" : panel.DisplayText(e, request.Values);
                if (e.Shape != null)
                {
                    bool disabled = e.Binding != null && request.Values.GetValueOrDefault(e.Binding) == "disabled";
                    bool family = PluginSelectorFrame.IsFamily(e.Shape) || PluginSelectorFrame.IsPicker(e.Shape);
                    if (family && request.Pressed == e.Id) overlay.Pressed = e.Id;
                    controls.Add(new(e.Id, family ? "family" : "selector", text, rect.X - frame.X, rect.Y - frame.Y, rect.Width, rect.Height,
                        disabled ? null : e.Binding, Clip: SimsVectorUiKit.SelectorClip(e.Shape, scale)));
                }
                else if (e.Kind == PanelDescription.Kind.Slider)
                    controls.Add(new(e.Id, "slider", e.Id, rect.X - frame.X, rect.Y - frame.Y, rect.Width, rect.Height,
                        e.Binding, Minimum: (int)(e.Minimum ?? 0), Maximum: (int)(e.Maximum ?? 100), Travel: rect.Width - overlay.SegmentWidth(rect)));
                else if (e.Kind == PanelDescription.Kind.Button && e.Size.HasValue)
                {
                    if (request.Pressed == e.Id) overlay.Pressed = e.Id;
                    Add(e.Id, "button", text, rect, e.Binding);
                }
                else if (e.Kind == PanelDescription.Kind.CreationButton)
                {
                    if (request.Pressed == e.Id) overlay.Pressed = e.Id;
                    controls.Add(new(e.Id, "creationButton", text, rect.X - frame.X, rect.Y - frame.Y, rect.Width, rect.Height,
                        e.Binding, Clip: SimsVectorUiKit.CreationButton.Clip((int)rect.Width)));
                }
                else if (e.Resource == "plumbob:search")
                {
                    Add(e.Id, "search", e.Text ?? e.Id, rect, e.Binding);
                    if (e.Id == request.Editing)
                    {
                        overlay.PreviewSelection(e, request.Anchor, request.Caret);
                        Add(e.Id + "/clear", "clearSearch", "Clear", ClassicUi.SearchClear(rect));
                    }
                }
                else if (e.Kind == PanelDescription.Kind.NameField)
                {
                    if (e.Id == request.Editing) overlay.PreviewSelection(e, request.Anchor, request.Caret);
                    Add(e.Id, "nameField", e.Text ?? e.Id, rect, e.Binding);
                }
                else if (e.Kind == PanelDescription.Kind.FamilyRow)
                {
                    Add(e.Id, "familyRow", text, rect, e.Binding);
                    if (request.Hover == e.Id) overlay.Hover(new(rect.X + 30, rect.MidY), canvas, 1);
                    for (int i = 0; i < e.Members!.Length; i++)
                    {
                        var slot = OriginalFamilyPickerLayout.MemberFrameRect(new(rect.X, rect.Y), i);
                        string id = $"{e.Id}/{i}";
                        controls.Add(new(id, "familyRow", e.Members[i], slot.X - frame.X, slot.Y - frame.Y,
                            slot.Width, slot.Height, e.Binding, Value: e.Id));
                        if (request.Hover == id) overlay.Hover(new(slot.MidX, slot.MidY), canvas, 1);
                    }
                    continue;
                }
                else if (e.Kind == PanelDescription.Kind.FramedPortrait)
                    Add(e.Id, "framedPortrait", e.Id, rect, e.Action != null && values.GetValueOrDefault(e.Binding + ".state") != "disabled" ? e.Binding : null);
                else if (e.Kind is PanelDescription.Kind.Personality or PanelDescription.Kind.PointPool)
                    Add(e.Id, e.Kind == PanelDescription.Kind.Personality ? "personality" : "pointPool",
                        $"{e.Id} {PanelDescription.Points(e, request.Values)}", rect, e.Action != null ? e.Binding : null);
                else if (e.Direction != null)
                {
                    Add(e.Id, "arrow", text, rect, e.Binding);
                    if (request.Pressed == e.Id) overlay.Pressed = e.Id;
                }
                else
                {
                    Add(e.Id, e.Kind.ToString().ToLowerInvariant(), text, rect, e.Binding);
                    if (e.Kind == PanelDescription.Kind.Icon && request.Pressed == e.Id) overlay.Pressed = e.Id;
                }
                if (request.Hover == e.Id) overlay.Hover(new(rect.MidX, rect.MidY), canvas, 1);
            }
            var close = overlay.CloseRect(canvas);
            if (open == null && placement == null) Add("close", "button", overlay.CloseLabel, close);
            if (request.Hover == "close") overlay.Hover(new(close.MidX, close.MidY), canvas, 1);
            foreach (var item in overlay.DrawItems(canvas))
            {
                var r = item.Rect;
                draws.Add(new(item.Image.Texture, new Vector4((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height) * scale, item.UV));
            }
        }

        void AddTrack(string owner, CGRect bar, int first, int maximum, int count, double height)
        {
            var thumb = ClassicScrollbar.ScrollbarThumbRect(bar, first, maximum, height);
            void Page(string id, double top, double bottom, int step)
            {
                if (bottom <= top) return;
                controls.Add(new($"{owner}/{id}", "scroll", step < 0 ? "Page up" : "Page down",
                    bar.X - frame.X, top - frame.Y, bar.Width, bottom - top, Owner: owner,
                    ScrollTo: Math.Clamp(first + step, 0, maximum)));
            }
            Page("above", bar.Y + height, thumb.Y, -count);
            Page("below", thumb.MaxY, bar.MaxY - height, count);
            controls.Add(new($"{owner}/thumb", "thumb", "Scroll", thumb.X - frame.X, thumb.Y - frame.Y,
                thumb.Width, thumb.Height, Owner: owner, ScrollTo: first, Maximum: maximum,
                Travel: bar.Height - 3 * height));
        }

        void Add(string id, string kind, string label, CGRect r, string? binding = null) =>
            controls.Add(new(id, kind, label, r.X - frame.X, r.Y - frame.Y, r.Width, r.Height, binding));

        var surface = new StudioCanvas((int)Math.Ceiling(frame.Width * scale), (int)Math.Ceiling(frame.Height * scale));
        var origin = new Vector2((float)frame.X, (float)frame.Y) * scale;
        foreach (var draw in draws) surface.Draw(draw, origin);
        return new(surface.Png(), frame.Width, frame.Height, controls) { Placement = placement };
    }

    private static Placement Arrange(PluginWindow window, OriginalPluginPanelOverlay overlay, CGSize canvas,
        CGRect frame, List<Control> controls)
    {
        var source = new Dictionary<string, PluginControl>(StringComparer.Ordinal);
        void Collect(PluginControl[] children)
        {
            foreach (var child in children)
            {
                if (child.Kind is not ("column" or "row" or "grid" or "selectorGroup")) source.Add(child.Id!, child);
                if (child.Children != null) Collect(child.Children);
            }
        }
        Collect(window.Layout);
        int left = window.Padding;
        int top = window.Hud || window.FullScreen || window.Plain ? left : TitleHeight;
        int bottom = window.Hud || window.FullScreen || window.Plain ? left : FooterHeight;
        var items = new List<PluginControl>();
        foreach (var element in overlay.Description.Elements)
        {
            var item = source[element.Id];
            var r = overlay.ElementRect(element, canvas);
            int x = (int)(r.X - frame.X), y = (int)(r.Y - frame.Y);
            controls.Add(new(element.Id, item.Kind, item.Text ?? element.Id, x, y, r.Width, r.Height));
            bool well = item.Kind is "well" or "previewWell";
            bool intrinsic = item.Kind is "selector" or "arrow" or "framedPortrait" or "personality" or "pointPool";
            items.Add(item.At(x - left, y - top, intrinsic ? null : (int)r.Width, well ? (int)r.Height : null)
                with { Children = null });
        }
        var flat = window with { Layout = items.ToArray(), ContentHeight = window.FullScreen ? null : (int)frame.Height - top - bottom };
        return new(JsonSerializer.Deserialize<JsonElement>(flat.ToJson()),
            window.Width - 2 * left - (window.Hud ? HudCloseReserve : 0),
            (window.PanelMode != null ? (int)frame.Height : window.Hud ? HudHeightLimit : PanelDescription.LogicalHeight) - top - bottom);
    }
}
