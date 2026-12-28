using System.Text.Json;
using System.Text.Json.Serialization;

namespace SimsNative.Plugins;

public interface IPluginWindows
{
    IEnumerable<PluginWindow> Windows { get; }
}

public interface IPluginPanelInput
{
    void OnPanelInput(string panelId, string action, string value);
}

[JsonConverter(typeof(JsonStringEnumConverter<ButtonSize>))]
public enum ButtonSize
{
    [JsonStringEnumMemberName("compact")] Compact,
    [JsonStringEnumMemberName("standard")] Standard,
    [JsonStringEnumMemberName("large")] Large
}

public readonly record struct PluginButtonMetrics(int Width, int Height, int Inset, int MinimumWidth)
{
    public int Fit(double textWidth, int? inset = null) => Math.Max(MinimumWidth, checked((int)Math.Ceiling(textWidth) + 2 * (inset ?? Inset)));
}

public sealed record PluginLabelStyle(int Size, string Align = "left", string Vertical = "middle")
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? Tone { get; init; }

    public bool IsValid() => Tone is null or "lcd" or "bright" && Size is 8 or 9 or 10 or 12 or 14 or 16 or 18 &&
        Align is "left" or "center" or "right" && Vertical is "top" or "middle" or "bottom";
}

public sealed record PluginControl(string Kind, string? Id = null, string? Text = null, string? Binding = null,
    string? Action = null, string? Resource = null, int? Height = null, int? Width = null,
    string? Tooltip = null, double? Minimum = null, double? Maximum = null, PluginControl[]? Children = null)
{
    public int? X { get; init; }
    public int? Y { get; init; }
    public int? Columns { get; init; }
    public ButtonSize? Size { get; init; }
    public PluginLabelStyle? LabelStyle { get; init; }

    public PluginControl At(int x, int y, int? width = null, int? height = null) =>
        this with { X = x, Y = y, Width = width ?? Width, Height = height ?? Height };

    public string[]? Members { get; init; }
    public PluginOption[]? Options { get; init; }
    public string? Direction { get; init; }
    public string? Shape { get; init; }
    public string? Glyph { get; init; }
    public bool? Deboss { get; init; }
}

public readonly record struct PluginSelectorFrame(int X, int Y, int Width, int Height, string Resource)
{
    public static int RelationshipIndex(string? shape) => shape switch
    {
        "relFamily" => 0, "relFriends" => 1, "relFamous" => 2, "relAll" => 3, _ => -1
    };

    public static int InventoryIndex(string? shape) => shape switch
    {
        "invMagic" => 0, "invIngredients" => 1, "invOther" => 2, _ => -1
    };

    public static bool IsFilter(string? shape) => InventoryIndex(shape) >= 0 || RelationshipIndex(shape) >= 0;

    public static bool IsAgeRow(string? shape) => shape is "toddler" or "ageChild" or "ageAdult" or "ageExtra";
    public static bool IsPicker(string? shape) => shape is "addFamily" or "deleteFamily" or "moveIn";
    public static bool IsFamily(string? shape) => shape is "addPerson" or "deletePerson" or "editPerson";

    public static PluginSelectorFrame For(string? shape) => shape switch
    {
        "invMagic" => new(0, 0, 20, 20, "UIGraphics/CPanel/Buttons/InventoryMagicSort.bmp"),
        "invIngredients" => new(0, 21, 20, 20, "UIGraphics/CPanel/Buttons/InventoryOtherSort.bmp"),
        "invOther" => new(0, 42, 20, 20, "UIGraphics/CPanel/Buttons/InventoryGiftSort.bmp"),
        "relFamily" => new(1, 0, 20, 20, "UIGraphics/CPanel/Buttons/RelFamilySort.bmp"),
        "relFriends" => new(0, 21, 20, 20, "UIGraphics/CPanel/Buttons/RelFriendSort.bmp"),
        "relFamous" => new(0, 42, 20, 20, "UIGraphics/CPanel/Buttons/RelStarSort.bmp"),
        "relAll" => new(0, 63, 20, 20, "UIGraphics/CPanel/Buttons/RelAllSort.bmp"),
        "addFamily" => new(0, 0, 92, 62, "UIGraphics/Nbhd/PAFAddFamily.bmp"),
        "deleteFamily" => new(92, 0, 92, 62, "UIGraphics/Nbhd/PAFDeleteFamily.bmp"),
        "moveIn" => new(184, 0, 164, 62, "UIGraphics/Nbhd/PAFMoveIn.bmp"),
        "addPerson" => new(0, 0, 139, 103, "UIGraphics/Nbhd/AddPersonBtn.bmp"),
        "deletePerson" => new(1, 105, 149, 99, "UIGraphics/Nbhd/DeletePersonBtn.bmp"),
        "editPerson" => new(1, 208, 137, 99, "UIGraphics/Nbhd/EditPersonBtn.bmp"),
        "child" => new(10, 10, 92, 90, "UIGraphics/Nbhd/DesignCharChildBtn.bmp"),
        "adult" => new(101, 0, 57, 100, "UIGraphics/Nbhd/DesignCharAdultBtn.bmp"),
        "toddler" => new(0, 25, 46, 75, "plumbob:toddler"),
        "ageChild" => new(47, 6, 36, 94, "plumbob:ageChild"),
        "ageAdult" => new(84, 1, 36, 99, "plumbob:ageAdult"),
        "ageExtra" => new(121, 0, 39, 100, "plumbob:ageExtra"),
        "light" => new(0, 101, 55, 71, "UIGraphics/Nbhd/DesignCharLightBtn.bmp"),
        "medium" => new(56, 101, 46, 71, "UIGraphics/Nbhd/DesignCharMediumBtn.bmp"),
        "dark" => new(103, 101, 57, 71, "UIGraphics/Nbhd/DesignCharDarkBtn.bmp"),
        "male" => new(4, 173, 98, 111, "UIGraphics/Nbhd/DesignCharMaleBtn.bmp"),
        "female" => new(103, 173, 57, 121, "UIGraphics/Nbhd/DesignCharFemaleBtn.bmp"),
        _ => throw new ArgumentException($"Unknown selector shape '{shape}'")
    };
}

public sealed record PluginItemIcon(int Expansion, string File, ushort Bitmap);

public sealed record PluginOption(string Value, string Text)
{
    public PluginItemIcon? Icon { get; init; }
    public int? Count { get; init; }
    public string[]? Members { get; init; }

    public static void Validate(PluginOption[]? options, int width, int height, bool radio, bool dropdown) =>
        Validate(options, width, height, radio, dropdown, null);

    public static void Validate(PluginOption[]? options, int width, int height, bool radio, bool dropdown, string? familyBinding) =>
        Validate(options, width, height, radio, dropdown, familyBinding, false);

    public static void Validate(PluginOption[]? options, int width, int height, bool radio, bool dropdown,
        string? familyBinding, bool inventory)
    {
        if (options is not { Length: >= 1 and <= 256 } || width < 64 ||
            (inventory ? height != PlumbobUI.InventoryHeight :
             radio ? height != options.Length * PlumbobUI.RadioPitch : dropdown ? height != PlumbobUI.DropdownHeight : height < 72))
            throw new ArgumentException("Expected 1–256 options, width of at least 64 and room for all controls");
        if (familyBinding != null)
        {
            if (height % PlumbobUI.FamilyRowHeight != 0 || height > 6 * PlumbobUI.FamilyRowHeight)
                throw new ArgumentException("A family list shows two to six full rows");
            if (options.Length > height / PlumbobUI.FamilyRowHeight) width -= PlumbobUI.FamilyScrollReserve;
        }
        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (var option in options)
        {
            if (option is null || string.IsNullOrWhiteSpace(option.Value) || option.Value.Length > 256 ||
                option.Value.Any(char.IsControl) || !values.Add(option.Value) ||
                string.IsNullOrWhiteSpace(option.Text) || option.Text.Length > 256 || option.Text.Any(char.IsControl))
                throw new ArgumentException("Options need a unique value and a single-line caption of up to 256 characters");
            if (inventory)
            {
                if (option.Icon is not { Expansion: >= 0 and <= 7, File.Length: > 4 and <= 128, Bitmap: > 0 } icon ||
                    !icon.File.EndsWith(".iff", StringComparison.OrdinalIgnoreCase) || icon.File.IndexOfAny(['/', '\\', ':']) >= 0 ||
                    icon.File.Any(char.IsControl) || option.Count is < 1 or > 9999)
                    throw new ArgumentException("Inventory items need an installed IFF bitmap and a count from 1 to 9999");
            }
            else if (option.Icon != null || option.Count != null)
                throw new ArgumentException("Only inventory options accept item icons and counts");
            if (familyBinding == null)
            {
                if (option.Members != null) throw new ArgumentException("Only a family list accepts portraits in its options");
                continue;
            }
            if (option.Members is not { Length: >= 1 and <= PlumbobUI.FamilyMemberLimit } members ||
                members.Any(m => !PluginWindow.ValidId(m) || m.Length > 60 || m == familyBinding || m + ".tip" == familyBinding) ||
                width < PlumbobUI.FamilyRowWidth(members.Length))
                throw new ArgumentException("Each family needs room for one to eight portrait bindings");
        }
    }
}

public sealed record PluginDialogResource(int Expansion, string File, ushort Message, ushort Title = 0, ushort Bitmap = 0);

public record PluginMessage(string Message, string? MessageBinding = null);

public sealed record PluginDialogButton(string Action, string? Text = null, ushort StringIndex = 0, string? Binding = null);

public sealed record PluginChoice(string Message, PluginDialogButton[] Buttons, string? MessageBinding = null)
    : PluginMessage(Message, MessageBinding);

public sealed record PluginConfirmation(string Message, bool IncludeCancel = false, string? MessageBinding = null)
    : PluginMessage(Message, MessageBinding);

public sealed record PluginTextEntry(string Message, string InitialText = "", string? TextBinding = null, string? MessageBinding = null, bool IncludeCancel = false)
    : PluginMessage(Message, MessageBinding);

public sealed record PluginRecipe(string Title, string Description, int[] Ingredients, string? Station = null);
public sealed record PluginBook(string Kind, PluginRecipe[]? Entries = null) : PluginMessage("");

public sealed record PluginContact(string Id, string Name);
public sealed record PluginPhoneFamily(string Name, params PluginContact[] Contacts);
public sealed record PluginPhoneBook(PluginPhoneFamily[] Families) : PluginMessage("")
{
    public string? ContactId(int number)
    {
        foreach (var family in Families)
        {
            if (number >= 1 && number <= family.Contacts.Length) return family.Contacts[number - 1].Id;
            number -= family.Contacts.Length;
        }
        return null;
    }
}

public sealed record PluginBiography(string InitialText = "", string? TextBinding = null) : PluginMessage("")
{
    public const int Limit = 2048;

    public static bool ValidText(string? text) => text != null && System.Text.Encoding.UTF8.GetByteCount(text) <= Limit &&
        !text.Any(c => c != '\n' && char.IsControl(c) || c is '\u2028' or '\u2029');
}

public static class PlumbobUI
{
    public const int Gap = 6;
    public const int Padding = 16;
    public const int TitleHeight = 36;
    public const int ButtonHeight = 33;
    public const int CreationButtonHeight = 62;
    public const int MinimumCreationButtonWidth = 110;
    public const int MinimumButtonWidth = 100;
    public const int ButtonInset = 22;
    public static PluginButtonMetrics ButtonMetrics(ButtonSize size) => size switch
    {
        ButtonSize.Compact => new(65, ButtonHeight, 10, 65),
        ButtonSize.Standard => new(MinimumButtonWidth, ButtonHeight, ButtonInset, MinimumButtonWidth),
        ButtonSize.Large => new(200, CreationButtonHeight, 35, MinimumCreationButtonWidth),
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    public const int ButtonBottomMargin = 21;
    public const int FooterHeight = 12 + ButtonHeight + ButtonBottomMargin;
    public const int CheckInset = 19;
    public const int MinimumRowHeight = 18;

    public static PluginDialogButton Answer(string action, string text, string? binding = null) =>
        new(action, text, Binding: binding);
    public static PluginDialogButton Answer(string action, ushort stringIndex) => new(action, StringIndex: stringIndex);
    public static PluginWindow Choice(string id, string title, string message, params PluginDialogButton[] buttons) =>
        new(id, title, 0, []) { Choice = new(message, buttons) };
    public static PluginWindow Choice(string id, PluginDialogResource resource, params PluginDialogButton[] buttons) =>
        Choice(id, "", "", buttons) with { Resource = resource };
    public static PluginWindow Confirmation(string id, PluginDialogResource resource, bool includeCancel = false) =>
        Confirmation(id, "", "", includeCancel) with { Resource = resource };
    public static PluginWindow Spellbook(string id, string family, bool child = false, PluginRecipe[]? entries = null) =>
        new(id, family, 0, []) { Book = new(child ? "childSpellbook" : "spellbook", entries) };
    public static PluginWindow Cookbook(string id, string family, PluginRecipe[]? entries = null) =>
        new(id, family, 0, []) { Book = new("cookbook", entries) };
    public static PluginWindow PhoneBook(string id, string caller, params PluginPhoneFamily[] families) =>
        new(id, caller, 0, []) { PhoneBook = new(families) };
    public static PluginWindow Biography(string id, string initialText = "", string? textBinding = null) =>
        new(id, "", 0, []) { Biography = new(initialText, textBinding) };
    public static PluginWindow Notice(string id, string title, string message, string? messageBinding = null) =>
        new(id, title, 0, []) { Notice = new(message, messageBinding) };
    public static PluginWindow TextEntry(string id, string title, string message, string initialText = "",
        string? textBinding = null, string? messageBinding = null, bool includeCancel = false) =>
        new(id, title, 0, []) { TextEntry = new(message, initialText, textBinding, messageBinding, includeCancel) };
    public static PluginWindow Notice(string id, PluginDialogResource resource) =>
        Notice(id, "", "") with { Resource = resource };
    public static PluginWindow TextEntry(string id, PluginDialogResource resource, string initialText = "", bool includeCancel = false) =>
        TextEntry(id, "", "", initialText, includeCancel: includeCancel) with { Resource = resource };
    public static PluginWindow Confirmation(string id, string title, string message, bool includeCancel = false, string? messageBinding = null) =>
        new(id, title, 0, []) { Confirmation = new(message, includeCancel, messageBinding) };
    public static PluginWindow Window(string id, string title, int width, params PluginControl[] layout) => new(id, title, width, layout);
    public static PluginWindow GameplayPanel(string id, string title, string mode, params PluginControl[] layout) =>
        Panel(id, title, 800, 183, layout) with { PanelMode = mode };
    public static PluginWindow Panel(string id, string title, int width, int height, params PluginControl[] layout) =>
        new(id, title, width, layout, Padding: 0) { Plain = true, ContentHeight = height };
    public static PluginWindow Screen(string id, string title, params PluginControl[] layout) =>
        new(id, title, 800, layout, Padding: 0) { FullScreen = true };
    public const int HudHeightLimit = 180;
    public const int HudCloseReserve = 17;
    public static PluginWindow Hud(string id, string title, int width, params PluginControl[] layout) =>
        new(id, title, width, layout, Gap: 3, Padding: 5) { Hud = true };
    public static PluginControl Icon(string id, string text, string resource, int width, int height) =>
        new("icon", id, text, Resource: resource, Action: id, Width: width, Height: height, Tooltip: text);
    public static PluginControl Deboss(PluginControl control, bool enabled = true) =>
        control with { Deboss = enabled };
    public const int PortraitSize = 45;
    public const int FamilyRowHeight = 68;
    public const int FamilyScrollReserve = 32;
    public const int FamilyMemberLeft = 110, FamilyMemberTop = 20, FamilyMemberPitch = 48, FamilyMemberLimit = 8;

    public static int FamilyRowWidth(int members)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(members, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(members, FamilyMemberLimit);
        return FamilyMemberLeft + (members - 1) * FamilyMemberPitch + PortraitSize + 20;
    }
    public const int ArrowWidth = 18, ArrowHeight = 34;
    public static string ArrowResource(string? direction) => direction switch
    {
        "left" => "UIGraphics/Nbhd/DesignCharSkinsLeftBtn.bmp",
        "right" => "UIGraphics/Nbhd/DesignCharSkinsRightBtn.bmp",
        _ => throw new ArgumentException("Arrow direction must be left or right")
    };
    public static PluginControl Arrow(string id, string text, string direction, string? binding = null) =>
        new("arrow", id, text, binding) { Direction = direction };
    public static PluginControl Selector(string id, string text, string shape, string? binding = null, string? glyph = null) =>
        new("selector", id, text, binding) { Shape = shape, Glyph = glyph };
    public static PluginControl SelectorGroup(params PluginControl[] children) => new("selectorGroup", Children: children);
    public static PluginControl Need(string id, double minimum = -100, double maximum = 100) =>
        new("need", id, Binding: id, Minimum: minimum, Maximum: maximum, Width: 60, Height: 5);
    public static PluginControl Grid(int columns, params PluginControl[] children) =>
        new PluginControl("grid", Children: children) { Columns = columns };
    public static PluginControl Row(params PluginControl[] children) => new("row", Children: children);
    public const int WellInset = 13;
    public const int MinimumWellSize = 40;
    public const int MinimumPreviewSize = 64;
    public const int PreviewInset = 22;
    public static PluginControl PreviewWell(string id, params PluginControl[] children) => new("previewWell", id, Children: children);
    public static PluginControl Well(string id, params PluginControl[] children) => new("well", id, Children: children);
    public static PluginControl Column(params PluginControl[] children) => new("column", Children: children);
    public static PluginControl Label(string id, string text, string? binding = null) => new("label", id, text, binding);
    public static PluginControl Label(string id, string text, int size, string align = "left", string vertical = "middle", string? binding = null) =>
        Label(id, text, binding) with { LabelStyle = new(size, align, vertical) };
    public static PluginControl CreationButton(string id, string text, string? action = null, string? binding = null) =>
        new("creationButton", id, text, Binding: binding ?? id, Action: action ?? id);
    public static PluginControl Button(string id, string text, string? action = null) => new("button", id, text, Action: action ?? id);
    public static PluginControl Button(string id, string text, ButtonSize size, string? action = null, string? binding = null) =>
        new("button", id, text, Binding: binding ?? id, Action: action ?? id) { Size = size };
    public const int NameFieldHeight = 42;
    public static PluginControl NameField(string id, string placeholder = "") => new("nameField", id, placeholder, id, id);
    public static PluginControl Input(string id, string placeholder = "") => new("input", id, placeholder, id, id);
    public static PluginControl SearchField(string id, string placeholder = "Search") =>
        Input(id, placeholder) with { Resource = "plumbob:search" };
    public static PluginControl Checkbox(string id, string text) => new("checkbox", id, text, id, id);
    public static PluginControl Slider(string id, int minimum = 0, int maximum = 100) => new("slider", id, Binding: id, Action: id, Minimum: minimum, Maximum: maximum);
    public const int TraitWidth = 59, PoolWidth = 149, PointHeight = 25;
    public static PluginControl PersonalityMeter(string id, string? action = null) =>
        new("personality", id, Binding: id, Action: action);
    public static PluginControl PointPool(string id) => new("pointPool", id, Binding: id);
    public static PluginControl Meter(string id, double minimum = 0, double maximum = 100) => new("meter", id, Binding: id, Minimum: minimum, Maximum: maximum);
    public const int DropdownHeight = 22;
    public const int RadioPitch = 25;
    public static PluginOption Option(string value, string text) => new(value, text);
    public static PluginControl SelectList(string id, int height, params PluginOption[] options) =>
        new PluginControl("select", id, Binding: id, Action: id, Height: height) { Options = options };
    public static PluginControl Dropdown(string id, params PluginOption[] options) =>
        new PluginControl("dropdown", id, Binding: id, Action: id) { Options = options };
    public static PluginControl Radio(string id, params PluginOption[] options) =>
        new PluginControl("radio", id, Binding: id, Action: id) { Options = options };
    public static PluginControl List(string id, int height) => new("list", id, Binding: id, Height: height);
    public static PluginOption FamilyOption(string value, string text, params string[] members) =>
        new(value, text) { Members = members };
    public const int InventoryHeight = 60;
    public static PluginControl Inventory(string id, params PluginOption[] options) =>
        new PluginControl("inventory", id, Binding: id, Action: id) { Options = options };
    public static PluginOption InventoryItem(string value, string text, PluginItemIcon icon, int count = 1) =>
        new(value, text) { Icon = icon, Count = count };

    public static PluginControl FamilyList(string id, int visibleRows, params PluginOption[] options) =>
        new PluginControl("familyList", id, Binding: id, Action: id, Height: checked(visibleRows * FamilyRowHeight)) { Options = options };
    public static PluginControl FamilyRow(string id, string text, string binding, params string[] members) =>
        new("familyRow", id, text, binding) { Members = members };
    public static PluginControl FramedPortrait(string id, string? action = null) => new("framedPortrait", id, Binding: id, Action: action);
    public static PluginControl Portrait(string id, int size, string? action = null) => new("portrait", id, Binding: id, Action: action, Height: size, Width: size);
    public static PluginControl Image(string id, string resource, int width, int height) => new("image", id, Resource: resource, Height: height, Width: width);
    public static PluginControl Rule(string id) => new("rule", id);
}

public readonly record struct PluginControlFrame(PluginControl Control, int X, int Y, int Width, int Height);
public sealed record PluginWindowLayout(int Height, IReadOnlyList<PluginControlFrame> Controls);

public sealed record PluginWindow(string Id, string Title, int Width, PluginControl[] Layout,
    int Gap = PlumbobUI.Gap, int Padding = PlumbobUI.Padding)
{
    public int SchemaVersion { get; init; } = 1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hud { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FullScreen { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Plain { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public string? PanelMode { get; init; }
    public int? ContentHeight { get; init; }
    public string? TitleBinding { get; init; }
    public PluginConfirmation? Confirmation { get; init; }
    public PluginMessage? Notice { get; init; }
    public PluginChoice? Choice { get; init; }
    public string? PortraitBinding { get; init; }
    public string? Illustration { get; init; }
    public PluginDialogResource? Resource { get; init; }
    public PluginTextEntry? TextEntry { get; init; }
    public PluginBiography? Biography { get; init; }
    public PluginBook? Book { get; init; }
    public PluginPhoneBook? PhoneBook { get; init; }
    [JsonIgnore]
    public PluginMessage? Dialog => Notice ?? (PluginMessage?)TextEntry ?? (PluginMessage?)Choice ?? (PluginMessage?)Confirmation ?? (PluginMessage?)Biography ?? (PluginMessage?)PhoneBook ?? Book;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    public string ToJson()
    {
        if (Dialog is null)
        {
            Arrange();
            return JsonSerializer.Serialize(this, Json);
        }
        ValidateDialog();
        if (Book != null)
            return JsonSerializer.Serialize(new { SchemaVersion, Id, Title, Book = new { Book.Kind, Book.Entries } }, Json);
        if (PhoneBook != null)
            return JsonSerializer.Serialize(new { SchemaVersion, Id, Title, PhoneBook = new { PhoneBook.Families } }, Json);
        if (Biography != null)
            return JsonSerializer.Serialize(new { SchemaVersion, Id, Title, Biography = new { Biography.InitialText, Biography.TextBinding } }, Json);
        return JsonSerializer.Serialize(new { SchemaVersion, Id, Title, TitleBinding, Confirmation, Notice, TextEntry, Choice, Resource, PortraitBinding, Illustration }, Json);
    }

    public void ValidateDialog()
    {
        if (FullScreen || Plain || ContentHeight != null) throw new ArgumentException("Only a custom layout accepts a content height");
        int count = (Confirmation is null ? 0 : 1) + (Notice is null ? 0 : 1) + (TextEntry is null ? 0 : 1) + (Choice is null ? 0 : 1);
        static bool Name(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 128 && !value.Any(char.IsControl);
        if (Book is { } recipes)
        {
            if (Hud || count != 0 || Biography != null || PhoneBook != null || SchemaVersion != 1 || !ValidId(Id) ||
                !Name(Title) || TitleBinding != null || Width != 0 || Layout is { Length: > 0 } ||
                Resource != null || Illustration != null || PortraitBinding != null ||
                recipes.Message != "" || recipes.MessageBinding != null ||
                recipes.Kind is not ("spellbook" or "childSpellbook" or "cookbook") ||
                recipes.Entries is { Length: 0 or > 128 })
                throw new ArgumentException("Choose a book type and family name, with one to 128 optional entries");
            foreach (var recipe in recipes.Entries ?? [])
                if (recipe == null || !Name(recipe.Title) || string.IsNullOrWhiteSpace(recipe.Description) ||
                    recipe.Description.Length > 2048 || recipe.Description.Any(c => char.IsControl(c) && c is not ('\n' or '\r')) ||
                    recipe.Ingredients is not { Length: >= 1 and <= 3 } || recipe.Ingredients.Any(i => i is < 1 or > 31) ||
                    recipe.Station is not (null or "childCharmMaker" or "charmMaker" or "wandCharger" or "oven" or "nectarPress"))
                    throw new ArgumentException("Each entry needs a title, description, one to three ingredient IDs and an optional station");
            return;
        }
        if (PhoneBook is { } book)
        {
            if (Hud || count != 0 || Biography != null || SchemaVersion != 1 || !ValidId(Id) || !Name(Title) || TitleBinding != null ||
                Width != 0 || Layout is { Length: > 0 } || Resource != null || Illustration != null || PortraitBinding != null ||
                book.Message != "" || book.MessageBinding != null || book.Families is not { Length: <= 256 })
                throw new ArgumentException("A phonebook needs a caller and a list of up to 256 families");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var family in book.Families)
            {
                if (family == null || !Name(family.Name) || family.Contacts is not { Length: > 0 and <= 256 })
                    throw new ArgumentException("Each phonebook family needs a name and at least one contact");
                foreach (var contact in family.Contacts)
                    if (contact == null || !Name(contact.Name) || !ValidId(contact.Id) || contact.Id.Length > 60 ||
                        !ids.Add(contact.Id) || ids.Count > 256)
                        throw new ArgumentException("Use up to 256 named contacts with unique IDs of up to 60 characters");
            }
            return;
        }
        if (Biography is { } bio)
        {
            if (Hud || count != 0 || SchemaVersion != 1 || !ValidId(Id) || Title != "" || TitleBinding != null ||
                Width != 0 || Layout is { Length: > 0 } || Resource != null || Illustration != null || PortraitBinding != null ||
                bio.Message != "" || bio.MessageBinding != null || !PluginBiography.ValidText(bio.InitialText) ||
                bio.TextBinding != null && !ValidId(bio.TextBinding))
                throw new ArgumentException("Expected a titleless biography editor with at most 2048 UTF-8 bytes");
            return;
        }
        if (Hud || count != 1 || SchemaVersion != 1 || !ValidId(Id) || Title is not { Length: <= 128 } ||
            TitleBinding is not null && !ValidId(TitleBinding) || Width != 0 || Layout is { Length: > 0 } ||
            Dialog?.Message is not { Length: <= 4096 } || (Resource?.Message ?? 0) == 0 && string.IsNullOrWhiteSpace(Dialog.Message) ||
            Dialog.MessageBinding is { } binding && !ValidId(binding))
            throw new ArgumentException("Expected one native dialog with a valid ID, title, message and bindings");
        if (Resource is { } source && (source.Expansion is < 0 or > 7 ||
            source.File is not { Length: > 4 and <= 128 } || !source.File.EndsWith(".iff", StringComparison.OrdinalIgnoreCase) ||
            source.File.IndexOfAny(['/', '\\', ':']) >= 0))
            throw new ArgumentException("Expected a game object IFF and a one-based dialog string number");
        if ((PortraitBinding is null ? 0 : 1) + (Illustration is null ? 0 : 1) + (Resource is { Bitmap: > 0 } ? 1 : 0) > 1 ||
            PortraitBinding is { } portrait && !ValidId(portrait) ||
            Illustration is { } path && (path.Length > 256 || !path.StartsWith("UIGraphics/", StringComparison.OrdinalIgnoreCase) ||
                !path.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase) || path.Contains("..") || path.Contains('\\') ||
                path.Contains(':') || path.Any(char.IsControl)))
            throw new ArgumentException("Choose one dialog picture, portrait binding or installed UIGraphics bitmap");
        if (Choice is { } choice)
        {
            if (choice.Buttons is not { Length: >= 1 and <= 3 })
                throw new ArgumentException("A choice needs one to three buttons");
            var actions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var button in choice.Buttons)
            {
                if (button is null || !ValidId(button.Action) || !actions.Add(button.Action) ||
                    button.Binding is { } keyName && !ValidId(keyName) ||
                    button.StringIndex > 0 && (Resource is null || button.Text is not null) ||
                    button.Text is { } text && (string.IsNullOrWhiteSpace(text) || text.Length > 64 || text.Any(char.IsControl)) ||
                    button.StringIndex == 0 && button.Text is null && button.Action != "cancel")
                    throw new ArgumentException("Use unique actions and a label or installed string for each button");
            }
        }
        if (TextEntry is { } entry && (entry.InitialText is not { Length: <= 64 } ||
            entry.InitialText.Any(char.IsControl) || entry.InitialText.IndexOfAny(['\u2028', '\u2029']) >= 0 ||
            entry.TextBinding is { } key && !ValidId(key)))
            throw new ArgumentException("Text entry requires a single line of up to 64 characters and a valid binding");
    }

    public PluginWindowLayout Arrange(Func<PluginControl, int, int>? measureHeight = null)
    {
        if (Dialog is not null || Resource is not null || Illustration is not null || PortraitBinding is not null)
            throw new ArgumentException("Native dialog options cannot be used with a custom layout");
        if (SchemaVersion != 1 || Width is < 140 or > 800 || Gap is < 0 or > 40 || Padding is < 0 or > 64
            || Title is not { Length: > 0 and <= 128 } || !ValidId(Id))
            throw new ArgumentException("Invalid window dimensions, schema, title or ID");
        if (PanelMode != null && (!Plain || Width != 800 || ContentHeight != 183 || PanelMode is not ("live" or "buy" or "build" or "options" or "camera")))
            throw new ArgumentException("Gameplay panels require a mode and an 800 by 183 plain layout");
        if (Plain && (Hud || FullScreen || Padding != 0 || ContentHeight is null or < 32))
            throw new ArgumentException("Plain panels need zero padding and a content height of at least 32");
        if (FullScreen && (Hud || Width != 800 || Padding != 0 || ContentHeight != null))
            throw new ArgumentException("Screens use the full 800 × 600 area with zero padding");
        if (ContentHeight is < 1 or > 600)
            throw new ArgumentException("Content height must fit the logical screen");
        if (Hud && (Width > 400 || Padding < 5))
            throw new ArgumentException("HUD strips need at least 5 pixels of padding and a width of 140 to 400");
        var elements = new List<PluginControlFrame>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        int nodes = 0;
        static int? FixedWidth(PluginControl item) => item.Kind switch
        {
            "button" when item.Size is { } size => item.Width ?? PlumbobUI.ButtonMetrics(size).Width,
            "framedPortrait" => PlumbobUI.PortraitSize,
            "arrow" => PlumbobUI.ArrowWidth,
            "selector" => PluginSelectorFrame.For(item.Shape).Width,
            "personality" => PlumbobUI.TraitWidth,
            "pointPool" => PlumbobUI.PoolWidth,
            _ => item.Width
        };
        int Place(PluginControl item, int x, int y, int available, int depth)
        {
            if (item is null || ++nodes > 129 || depth > 12 || item.Width is <= 0 or > 800 || item.Height is <= 0 or > 600)
                throw new ArgumentException("Invalid control or layout nesting");
            if (item.X.HasValue != item.Y.HasValue || item.X is < 0 or >= 800 || item.Y is < 0 or >= 600)
                throw new ArgumentException("Supply both x and y within the content area");
            if (item.Kind == "grid" ? item.Columns is not (>= 1 and <= 64) : item.Columns != null)
                throw new ArgumentException("Only a grid accepts a column count, from 1 to 64");
            if (item.LabelStyle is { } style && (item.Kind != "label" || !style.IsValid() || item.Height == null))
                throw new ArgumentException("Styled labels need a valid font, alignment and explicit height");
            if (item.Deboss.HasValue && item.Kind is not ("selector" or "icon" or "image"))
                throw new ArgumentException("Deboss requires a selector, icon or image");
            if (item.Kind != "selector" && (item.Shape != null || item.Glyph != null))
                throw new ArgumentException("Only selectors accept a shape or glyph");
            if (item.Kind != "arrow" && item.Direction != null)
                throw new ArgumentException("Only arrows accept a direction");
            if (item.Size.HasValue || item.Kind == "creationButton")
            {
                bool legacy = item.Kind == "creationButton" && item.Size == null;
                var size = item.Size ?? ButtonSize.Large;
                var metrics = PlumbobUI.ButtonMetrics(size);
                int buttonWidth = item.Width ?? (legacy ? available : metrics.Width);
                if (!legacy && item.Kind != "button" || item.Height.HasValue || buttonWidth < metrics.MinimumWidth ||
                    string.IsNullOrWhiteSpace(item.Text) || item.Text.Length > 256 || item.Text.Any(char.IsControl) ||
                    item.Resource != null || item.Minimum != null || item.Maximum != null ||
                    !ValidId(item.Action ?? item.Id) || !ValidId(item.Binding ?? item.Id))
                    throw new ArgumentException($"A {size} button needs a caption, a width of at least {metrics.MinimumWidth} and automatic height");
                item = item with
                {
                    Kind = size == ButtonSize.Large ? "creationButton" : "button",
                    Width = buttonWidth, Height = metrics.Height,
                    Binding = item.Binding ?? item.Id, Action = item.Action ?? item.Id
                };
            }
            if (item.Kind == "nameField")
            {
                if (item.Height != null || (item.Width ?? available) < 60 || item.Resource != null ||
                    item.Binding != null && !ValidId(item.Binding) || item.Action != null && !ValidId(item.Action))
                    throw new ArgumentException("Name fields use the original height and need at least 60 pixels of width");
                item = item with { Height = PlumbobUI.NameFieldHeight, Binding = item.Binding ?? item.Id, Action = item.Action ?? item.Id };
            }
            if (item.Members != null && item.Kind != "familyRow")
                throw new ArgumentException("Only a family row accepts members");
            if (item.Kind == "familyRow")
            {
                if (item.Members is not { Length: >= 1 and <= PlumbobUI.FamilyMemberLimit } members ||
                    members.Any(m => !ValidId(m) || m.Length > 60 || m == item.Binding || m + ".tip" == item.Binding) ||
                    (item.Width ?? available) < PlumbobUI.FamilyRowWidth(members.Length) ||
                    item.Height != null || string.IsNullOrWhiteSpace(item.Text) || item.Text.Length > 256 || item.Text.Any(char.IsControl) ||
                    !ValidId(item.Binding) || !ValidId(item.Action ?? item.Id) ||
                    item.Resource != null || item.Minimum != null || item.Maximum != null)
                    throw new ArgumentException("A family row needs a name, selection binding and space for one to eight portraits");
                item = item with { Height = PlumbobUI.FamilyRowHeight, Action = item.Action ?? item.Id };
            }
            if (item.Kind == "framedPortrait")
            {
                string? binding = item.Binding ?? item.Id;
                if (!ValidId(binding) || !ValidId(binding + ".state"))
                    throw new ArgumentException("Framed portrait bindings need a valid ID of up to 58 characters");
                if (item.Width != null || item.Height != null || item.Resource != null || item.Text != null ||
                    item.Action != null && !ValidId(item.Action))
                    throw new ArgumentException("Framed portraits use the original 45 × 45 frame and an optional action");
                item = item with { Width = PlumbobUI.PortraitSize, Height = PlumbobUI.PortraitSize, Binding = binding };
            }
            if (item.Kind is "personality" or "pointPool")
            {
                if (item.Width != null || item.Height != null || item.Resource != null || item.Minimum != null || item.Maximum != null ||
                    item.Action != null && (item.Kind == "pointPool" || !ValidId(item.Action)) ||
                    item.Binding != null && !ValidId(item.Binding))
                    throw new ArgumentException("Personality meters use fixed dimensions and point ranges");
                item = item with { Width = FixedWidth(item), Height = PlumbobUI.PointHeight, Binding = item.Binding ?? item.Id };
            }
            if (item.Kind is "selector" or "arrow")
            {
                var slot = item.Kind == "selector" ? PluginSelectorFrame.For(item.Shape)
                    : new PluginSelectorFrame(0, 0, PlumbobUI.ArrowWidth, PlumbobUI.ArrowHeight, PlumbobUI.ArrowResource(item.Direction));
                if (item.Glyph != null) _ = PluginSelectorFrame.For(item.Glyph);
                if (PluginSelectorFrame.IsFilter(item.Shape) && (item.Deboss == true || item.Glyph != null)
                    || PluginSelectorFrame.IsFilter(item.Glyph))
                    throw new ArgumentException("Filters use their own symbols and borders");
                if (item.Resource != null || item.Width != null || item.Height != null || string.IsNullOrWhiteSpace(item.Text) ||
                    item.Binding != null && !ValidId(item.Binding) || item.Action != null && !ValidId(item.Action))
                    throw new ArgumentException("Selectors and arrows need a label and use the original button dimensions");
                item = item with { Kind = "icon", Resource = slot.Resource, Width = slot.Width, Height = slot.Height,
                    Tooltip = item.Tooltip ?? item.Text };
            }
            int width = item.Width ?? available;
            if (width > available || width <= 0) throw new ArgumentException($"No room for {item.Id ?? item.Kind}");
            bool choice = item.Kind is "inventory" or "familyList" or "select" or "dropdown" or "radio";
            if (!choice && item.Options != null || Hud && choice)
                throw new ArgumentException("Options require an inventory, family list, select, dropdown or radio control in a window");
            if (item.Kind is "well" or "previewWell")
            {
                bool preview = item.Kind == "previewWell";
                int minimum = preview ? PlumbobUI.MinimumPreviewSize : PlumbobUI.MinimumWellSize;
                bool empty = item.Children is null or { Length: 0 };
                if (!ValidId(item.Id) || !ids.Add(item.Id!) || elements.Count >= 64 || Hud && item.Id == "close" ||
                    (empty ? item.Height is not int h || h < minimum : item.Height != null || item.Children!.Length > 64) ||
                    item.Text != null || item.Action != null || item.Binding != null || item.Tooltip != null ||
                    item.Resource != null || item.Minimum != null || item.Maximum != null || width < minimum)
                    throw new ArgumentException($"A well needs a unique ID, at least {minimum} pixels of width and either children or a height of at least {minimum}");
                int inset = preview ? PlumbobUI.PreviewInset : PlumbobUI.WellInset;
                x += (available - width) / 2;
                if (item.Height is int fixedHeight)
                {
                    elements.Add(new(item, x, y, width, fixedHeight));
                    return fixedHeight;
                }
                int index = elements.Count;
                elements.Add(new(item, x, y, width, 0));
                int body = Place(PlumbobUI.Column(item.Children!), x + inset, y + inset, width - 2 * inset, depth + 1);
                int total = Math.Max(minimum, body + inset + (preview ? 20 : 10));
                elements[index] = elements[index] with { Height = total };
                return total;
            }
            if (item.Kind == "selectorGroup")
            {
                if (item.Children is not { Length: > 0 and <= 7 } buttons || item.Height != null ||
                    buttons.Any(b => b?.Kind != "selector" || b.X != null || b.Y != null) || buttons.Select(b => b.Shape).Distinct().Count() != buttons.Length)
                    throw new ArgumentException("A selector group needs one button per shape");
                if (buttons.Any(b => PluginSelectorFrame.IsFamily(b.Shape) != PluginSelectorFrame.IsFamily(buttons[0].Shape)
                    || PluginSelectorFrame.IsPicker(b.Shape) != PluginSelectorFrame.IsPicker(buttons[0].Shape)
                    || (PluginSelectorFrame.InventoryIndex(b.Shape) >= 0) != (PluginSelectorFrame.InventoryIndex(buttons[0].Shape) >= 0)
                    || (PluginSelectorFrame.RelationshipIndex(b.Shape) >= 0) != (PluginSelectorFrame.RelationshipIndex(buttons[0].Shape) >= 0)))
                    throw new ArgumentException("Group only selectors from the same screen");
                var slots = buttons.Select(b => PluginSelectorFrame.For(b.Shape)).ToArray();
                int left = slots.Min(s => s.X), first = slots.Min(s => s.Y);
                int span = slots.Max(s => s.X + s.Width) - left;
                if (width < span) throw new ArgumentException("Selector group exceeds the available width");
                for (int i = 0; i < slots.Length; i++)
                    Place(buttons[i], x + (width - span) / 2 + slots[i].X - left, y + slots[i].Y - first, slots[i].Width, depth + 1);
                return slots.Max(s => s.Y + s.Height) - first;
            }
            if (item.Kind is "row" or "column" or "grid")
            {
                if (item.Children is not { Length: > 0 and <= 64 } children || item.Height != null ||
                    children.Any(child => child is null || child.Width is <= 0 or > 800))
                    throw new ArgumentException("Layout containers need children with valid widths and automatic height");
                if (item.Kind == "column")
                {
                    int cursor = 0, bottom = 0;
                    foreach (var child in children)
                    {
                        int dx = child.X ?? 0, dy = child.Y ?? cursor;
                        int span = width - dx;
                        if (child.X.HasValue && child.Width is int requested && requested <= span) span = requested;
                        int end = dy + Place(child, x + dx, y + dy, span, depth + 1);
                        bottom = Math.Max(bottom, end);
                        if (child.Y == null) cursor = end + Gap;
                    }
                    return bottom;
                }

                if (children.Any(c => c.X != null || c.Y != null))
                    throw new ArgumentException("Position the row or grid itself, or put individual controls in a column");
                bool grid = item.Kind == "grid";
                int columns = item.Columns ?? children.Length;
                int usable = width - Gap * (columns - 1);
                int free = columns;
                if (!grid)
                {
                    foreach (var child in children)
                        if (FixedWidth(child) is int fixedWidth) { usable -= fixedWidth; free--; }
                }
                if (usable < free) throw new ArgumentException("Row exceeds the available width");
                int height = 0;
                var groups = new List<(int Start, int Height)>(columns);
                for (int first = 0; first < children.Length; first += columns)
                {
                    groups.Clear();
                    int left = x, rowHeight = 0, remaining = usable, flexible = free;
                    for (int i = first; i < Math.Min(first + columns, children.Length); i++)
                    {
                        var child = children[i];
                        int? fixedWidth = FixedWidth(child);
                        int cell = !grid && fixedWidth.HasValue ? fixedWidth.Value : remaining / flexible;
                        if (grid || !fixedWidth.HasValue) { remaining -= cell; flexible--; }
                        int w = fixedWidth ?? cell;
                        if (w > cell) throw new ArgumentException("Control exceeds its grid cell");
                        int start = elements.Count;
                        int h = Place(child, left + (cell - w) / 2, y + height, w, depth + 1);
                        groups.Add((start, h));
                        rowHeight = Math.Max(rowHeight, h);
                        left += cell + Gap;
                    }
                    int end = elements.Count;
                    for (int i = groups.Count - 1; i >= 0; i--)
                    {
                        var group = groups[i];
                        int offset = (rowHeight - group.Height) / 2;
                        if (offset > 0)
                            for (int j = group.Start; j < end; j++)
                                elements[j] = elements[j] with { Y = elements[j].Y + offset };
                        end = group.Start;
                    }
                    height += rowHeight + Gap;
                }
                return height - Gap;
            }

            if (!ValidId(item.Id) || !ids.Add(item.Id!) || elements.Count >= 64 || item.Children is not null)
                throw new ArgumentException($"Invalid or duplicate control ID '{item.Id}'");
            if (Hud && (item.Id == "close" || item.Kind is "input" or "nameField" or "slider"))
                throw new ArgumentException("HUD strips reserve 'close' and do not accept text fields or sliders");
            if (item.Kind == "icon" && (item.Width is null || item.Height is null))
                throw new ArgumentException("Supply the width and height of one icon frame");
            int defaultHeight = item.Kind switch
            {
                "label" or "checkbox" or "meter" or "slider" => PlumbobUI.MinimumRowHeight,
                "dropdown" => PlumbobUI.DropdownHeight, "select" => 96,
                "radio" => (item.Options?.Length ?? 0) * PlumbobUI.RadioPitch,
                "personality" or "pointPool" => PlumbobUI.PointHeight,
                "nameField" => PlumbobUI.NameFieldHeight, "creationButton" => PlumbobUI.CreationButtonHeight,
                "inventory" => PlumbobUI.InventoryHeight,
                "familyList" => 2 * PlumbobUI.FamilyRowHeight,
                "familyRow" => PlumbobUI.FamilyRowHeight,
                "framedPortrait" => PlumbobUI.PortraitSize,
                "need" => 5, "icon" => 30, "list" => 70, "button" => PlumbobUI.ButtonHeight, "input" => 22, "image" or "portrait" => 40, "rule" => 2,
                _ => throw new ArgumentException($"Unknown control type '{item.Kind}'"),
            };
            int controlHeight = item.Height ?? Math.Max(defaultHeight, measureHeight?.Invoke(item, width) ?? 0);
            if (item.Kind == "input" && item.Resource == "plumbob:search" && (width < 64 || controlHeight < 18))
                throw new ArgumentException("Search fields need at least 64 by 18 pixels");
            if (choice) PluginOption.Validate(item.Options, width, controlHeight, item.Kind == "radio", item.Kind == "dropdown",
                item.Kind == "familyList" ? item.Binding ?? item.Id : null, item.Kind == "inventory");
            if (controlHeight > 600) throw new ArgumentException($"Control {item.Id} exceeds screen height");
            elements.Add(new(item, x, y, width, controlHeight));
            return controlHeight;
        }

        int top = FullScreen || Plain ? 0 : Hud ? Padding : PlumbobUI.TitleHeight;
        int availableWidth = Width - 2 * Padding - (Hud ? PlumbobUI.HudCloseReserve : 0);
        int contentHeight = Layout is { Length: 0 } && (FullScreen || ContentHeight.HasValue)
            ? ContentHeight ?? 600
            : Math.Max(ContentHeight ?? 0, Place(PlumbobUI.Column(Layout), Padding, top, availableWidth, 0));
        int height = Plain ? contentHeight : FullScreen ? Math.Max(600, contentHeight) : Hud
            ? Math.Max(32, contentHeight + 2 * Padding) : contentHeight + top + PlumbobUI.FooterHeight;
        if (Hud && height > PlumbobUI.HudHeightLimit)
            throw new ArgumentException($"HUD '{Id}' exceeds {PlumbobUI.HudHeightLimit} pixels");
        if (height > 600) throw new ArgumentException($"Window '{Id}' exceeds the logical screen height");
        return new(height, elements);
    }

    public string ToPanelJson()
    {
        if (Dialog is not null) return ToJson();
        var layout = Arrange();
        int height = layout.Height;
        var elements = layout.Controls.Select(rect =>
        {
            var item = rect.Control;
            return new
            {
                item.Id, item.Kind, item.Size, item.LabelStyle, item.Members, item.Options, item.Text, item.Resource, item.Tooltip, item.Shape, item.Glyph, item.Deboss, item.Direction, minimum = item.Minimum ?? (item.Kind == "need" ? -100.0 : (double?)null), item.Maximum,
                binding = item.Binding ?? (item.Kind is "inventory" or "familyList" or "select" or "dropdown" or "radio" or "input" or "checkbox" or "slider" or "portrait" or "meter" or "need" or "list" ? item.Id : null),
                action = item.Action ?? (item.Kind is "inventory" or "familyList" or "select" or "dropdown" or "radio" or "input" or "checkbox" or "slider" or "button" or "icon" ? item.Id : null),
                frame = new { rect.X, rect.Y, rect.Width, rect.Height }
            };
        });
        return JsonSerializer.Serialize(new
        {
            SchemaVersion, Id, Title, TitleBinding, Hud, fullScreen = FullScreen ? true : (bool?)null, plain = Plain ? true : (bool?)null, PanelMode, autoLayout = true,
            frame = new { x = (800 - Width) / 2, y = (600 - height) / 2, Width, height },
            elements
        }, Json);
    }

    internal static bool ValidId(string? id) => id is { Length: > 0 and <= 64 } &&
        id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '-' or '_');
}
