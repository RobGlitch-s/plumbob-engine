using SimsNative.Plugins;
using static SimsNative.Plugins.PlumbobUI;

public sealed class ConfirmationDemo : ISimsPlugin, IPluginWindows, IPluginPanelInput
{
    private IPluginContext context = null!;
    private readonly List<string> responses = [];

    public IEnumerable<PluginWindow> Windows =>
    [
        Choice("wish-code", new PluginDialogResource(1, "GenieLantern.iff", 1),
            Answer("money", 2), Answer("love", 3)),
        Choice("adopt-code", new PluginDialogResource(5, "DisplayFloorPetPen.iff", 9),
            Answer("male", 10), Answer("female", 11), new("cancel")),
        Confirmation("ride-code", new PluginDialogResource(5, "NeighborhoodPhonePlugin.iff", 5, 4, 5000)),
        Choice("club", "The Garden Club", "Would you like to start a garden club?",
            Answer("start", "Start a club"), new("cancel")) with { PortraitBinding = "organizer" },
        TextEntry("club-name", "The Garden Club", "What would you like to call your club?", includeCancel: true),
        Notice("club-done", "The Garden Club", "Your club has a name!", "summary"),
        Confirmation("code", "Save", "Do you want to save the game?", includeCancel: true),
        TextEntry("name-code", new PluginDialogResource(5, "DisplayFloorPetPen.iff", 3)),
        Notice("help-code", new PluginDialogResource(5, "NeighborhoodPhonePlugin.iff", 3, 4, 5000)),
        TextEntry("optional", "Photo Album", "Name your album", "Family", includeCancel: true),
        Window("guide-code", "Bringing a Pet Home", 318,
            Label("advice", "", "advice"),
            Rule("divider"),
            Row(Checkbox("ready", "I have everything my pet needs"),
                Button("details", "Show details") with { Width = 124, Binding = "caption" })),
        Window("results", "Dialog Responses", 300, List("history", 128), Button("optional", "Name Album"))
    ];

    public void Initialize(IPluginContext context) => this.context = context;

    public IEnumerable<PluginMenuEntry> GetMenuEntries(short simId, PluginObject target) =>
        context.Simulation.HouseholdSims.Any(s => s.ObjectId == target.ObjectId)
            ? [
                new("wish-code", "More Dialogs/Wish Code"), new("wish-json", "More Dialogs/Wish JSON"),
                new("adopt-code", "More Dialogs/Adoption Code"), new("adopt-json", "More Dialogs/Adoption JSON"),
                new("ride-code", "More Dialogs/Pickup Code"), new("ride-json", "More Dialogs/Pickup JSON"),
                new("club", "More Dialogs/Garden Club"),
                new("guide-code", "Pet Guide/From Code"), new("guide-json", "Pet Guide/From JSON"),
                new("code", "Dialog Examples/From Code"), new("json", "Dialog Examples/From JSON"),
                new("name-code", "Dialog Examples/Pet Code"), new("name-json", "Dialog Examples/Pet JSON"),
                new("help-code", "Dialog Examples/Shuttle Code"), new("help-json", "Dialog Examples/Shuttle JSON"),
                new("results", "Dialog Examples/Responses")
            ] : [];

    public void OnMenuEntry(short simId, PluginObject target, string entryId)
    {
        if (entryId == "club") context.SetPanelPortrait(entryId, "organizer", target.Guid);
        if (entryId == "results") context.SetPanelValue(entryId, "history", string.Join("\n", responses));
        if (entryId is "guide-code" or "guide-json")
        {
            ShowAdvice(entryId, false);
            context.SetPanelValue(entryId, "ready", "false");
        }
        context.ShowPanel(entryId);
    }

    private bool expanded;

    private void ShowAdvice(string panelId, bool details)
    {
        expanded = details;
        context.SetPanelValue(panelId, "advice", details
            ? "Choose a quiet corner for a pet bed and leave room for a food bowl. A cat will also need a litter box and a scratching post. Remember to set aside time to play together!"
            : "Is your home ready for a new pet?");
        context.SetPanelValue(panelId, "caption", details ? "Hide details" : "Show details");
    }

    public void OnPanelAction(string panelId, string action)
    {
        if (panelId == "results" && action == "optional")
        {
            context.ShowPanel("optional");
            return;
        }
        if (panelId == "club" && action == "start") context.ShowPanel("club-name");
        if (action == "details")
        {
            ShowAdvice(panelId, !expanded);
            return;
        }
        if (responses.Count == 7) responses.RemoveAt(0);
        responses.Add($"{panelId} {action}");
    }

    public void OnPanelInput(string panelId, string action, string value)
    {
        if (panelId == "club-name" && action == "submit")
        {
            context.SetPanelValue("club-done", "summary", $"Your garden club is called {value}.");
            context.ShowPanel("club-done");
        }
        if (action == "ready") context.SetPanelValue(panelId, action, value);
        else OnPanelAction(panelId, $"{action} {value}");
    }
}
