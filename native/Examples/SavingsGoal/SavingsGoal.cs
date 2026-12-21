using SimsNative.Plugins;
using static SimsNative.Plugins.PlumbobUI;

public sealed class SavingsGoal : ISimsPlugin, IPluginWindows, IPluginPanelInput
{
    private IPluginContext context = null!;

    private int? lastBalance;
    private static readonly string[] Goals = ["A new sofa", "A piano", "A bigger TV", "A stereo",
        "A hot tub", "A swimming pool", "A vacation", "A new house"];

    public void OnTick(long update)
    {
        if (lastBalance is not null && update % 15 == 0 && context.Simulation.HouseholdFunds != lastBalance)
            Refresh();
    }

    public IEnumerable<PluginWindow> Windows =>
    [
        Hud("tracker", "Savings", 214,
            Row(Icon("edit", "Set savings goal", "UIGraphics/CPanel/Buttons/Job.bmp", 27, 30),
                Column(Label("name", "A new sofa", "name") with { Height = 14 },
                    Row(Need("progress", 0, 100), Label("price", "", "price") with { Height = 14 })))),
        Window("goal", "Savings Goal", 268,
            Row(Input("name", "A new sofa"), Button("reset", "Reset") with { Width = 100 }),
            Row(Slider("amount", 1, 100) with { Tooltip = "Each step adds §100." },
                Label("price", "", "price") with { Width = 66 }),
            Row(Checkbox("funds", "Show household funds"),
                Label("status", "", "status") with { Width = 66 }))
    ];

    public void Initialize(IPluginContext context) => this.context = context;

    public IEnumerable<PluginMenuEntry> GetMenuEntries(short simId, PluginObject target) =>
        context.Simulation.HouseholdSims.Any(s => s.ObjectId == target.ObjectId)
            ? [new("edit", "Savings/Set Goal"), new("check", "Savings/Check Progress"),
                new("pin", "Savings/Track Savings"), new("tools", "Savings/Show Shortcuts"),
                new("plans", "Savings/Choose Goal")] : [];

    public void OnMenuEntry(short simId, PluginObject target, string entryId)
        => Open(entryId);

    private void Open(string action)
    {
        Refresh();
        context.ShowPanel(action switch
        {
            "pin" => "tracker", "tools" => "tools", "edit" => "goal", "plans" => "plans", _ => "progress"
        });
    }

    public void OnPanelAction(string panelId, string action)
    {
        if (panelId is "tracker" or "tools")
        {
            Open(action);
            return;
        }
        if (panelId != "goal" || action != "reset") return;
        foreach (var key in new[] { "amount", "name", "funds" }) context.Values.Remove(key);
        Refresh();
    }

    public void OnPanelInput(string panelId, string action, string value)
    {
        if (panelId == "plans")
        {
            if (!(action == "funds" && value is "true" or "false" ||
                  action == "name" && Goals.Contains(value) ||
                  action == "amount" && value is "5" or "10" or "25" or "50")) return;
        }
        else if (!(panelId == "goal" && action is "amount" or "name" or "funds" || panelId == "tools" && action == "funds")) return;
        context.Values[action] = value;
        Refresh();
    }

    private void Refresh()
    {
        string Read(string key) => context.Values.TryGetValue(key, out var value) ? value : "";
        int steps = int.TryParse(Read("amount"), out var n) ? Math.Clamp(n, 1, 100) : 50;
        int goal = steps * 100;
        int balance = context.Simulation.HouseholdFunds;
        lastBalance = balance;
        bool funds = Read("funds") == "true";
        string name = Read("name").Length == 0 ? "A new sofa" : Read("name");
        context.SetPanelValue("plans", "name", name);
        context.SetPanelValue("plans", "amount", steps.ToString());
        context.SetPanelValue("plans", "funds", funds ? "true" : "false");
        context.SetPanelValue("tools", "funds", funds.ToString());
        context.SetPanelValue("tracker", "name", name);
        context.SetPanelValue("tracker", "progress", (balance / steps).ToString());
        context.SetPanelValue("tracker", "price", funds ? $"§{balance:N0}" :
            balance >= goal ? "Goal met!" : $"§{goal - balance:N0} left");
        context.SetPanelValue("goal", "name", Read("name"));
        context.SetPanelValue("goal", "price", $"§{goal:N0}");
        context.SetPanelValue("goal", "amount", steps.ToString());
        context.SetPanelValue("goal", "funds", funds.ToString());
        context.SetPanelValue("goal", "status", funds ? $"§{balance:N0}" : "");
        context.SetPanelValue("progress", "name", name);
        context.SetPanelValue("progress", "progress", (balance / steps).ToString());
        context.SetPanelValue("progress", "balance", balance >= goal ? "You can afford it!" : $"Still to save   §{goal - balance:N0}");
    }
}
