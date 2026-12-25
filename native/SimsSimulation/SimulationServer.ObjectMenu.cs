using System.Text.Json;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class SimulationServer
{
    private (object[] Entries, XObject? Owner) ObjectMenu(XPerson actor, XObject clicked)
    {
        var target = InteractionMenus.Target(world!, clicked);
        if (world!.OffLotTransit.IsEntityOutsideLotBounds(world, clicked.Id) ||
            world.OffLotTransit.IsEntityOutsideLotBounds(world, target.Id))
            return ([], null);
        var describedTarget = pluginWorld?.Describe(target);
        var choices = InteractionMenus.Read(world, actor, clicked)
            .Select(choice => (choice, interaction: MenuIndex(choice)))
            .Where(item => plugins is null || describedTarget is null ||
                plugins.AllowInteraction(actor.Id, describedTarget, new(item.interaction, item.choice.ActionText ?? "", item.choice.Parameters[0], false) { FromPlayerMenu = true }))
            .ToArray();
        var nativeEntries = choices.Select(item => (object)new
        {
            name = item.choice.ActionText ?? throw new NotSupportedException("Native interaction name is unavailable."),
            interaction = item.interaction,
            param0 = item.choice.Parameters[0],
            global = false,
            objectID = item.choice.Owner?.Id,
        });
        var pluginEntries = (plugins is not null && describedTarget is not null && IsHouseholdPerson(actor)
            ? plugins.MenuEntries(actor.Id, describedTarget)
            : [])
            .Select(entry => (object)new
            {
                name = entry.Name,
                interaction = 0,
                param0 = 0,
                global = false,
                plugin = entry.PackId,
                entry = entry.Entry,
            });
        object[] entries = [.. nativeEntries, .. pluginEntries, .. VisitMenuEntries(actor, clicked), .. PhoneMenuEntries(actor, target)];
        return (entries, choices.Length > 0 ? choices[0].choice.Owner ?? target : entries.Length > 0 ? target : null);
    }

    private int[] HoverHighlight(JsonElement request)
    {
        if (world is null || world.ObjectById(selectedSim) is not XPerson actor ||
            !request.TryGetProperty("objectID", out var value) || !value.TryGetInt16(out var id) ||
            world.ObjectById(id) is not { } hovered)
            return [];
        return ObjectMenu(actor, hovered).Owner is { } owner
            ? MultiTileMembers(world, owner).Select(part => (int)part.Id).ToArray()
            : [];
    }
}
