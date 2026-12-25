using SimsNative.Plugins;

namespace Local.Generations;

internal sealed record TreeSlots(uint Focus, uint?[] Grandparents, uint?[] Parents, uint?[] Siblings, uint Partner, uint?[] Children);

internal static class FamilyTree
{
    public const int GrandparentSlots = 4;
    public const int ParentSlots = 2;
    public const int SiblingSlots = 3;
    public const int ChildSlots = 6;
    public const int OnlyChildSlot = ChildSlots;

    public static TreeSlots Arrange(Dictionary<uint, Person> people, uint focus)
    {
        var grandparents = new uint?[GrandparentSlots];
        var parents = new uint?[ParentSlots];
        var siblings = new uint?[SiblingSlots];
        var children = new uint?[ChildSlots + 1];
        if (!people.TryGetValue(focus, out var person))
            return new TreeSlots(focus, grandparents, parents, siblings, 0, children);

        parents[0] = Known(people, person.FirstParent);
        parents[1] = Known(people, person.SecondParent);
        for (var index = 0; index < ParentSlots; index++)
        {
            if (parents[index] is not { } parent) continue;
            grandparents[index * 2] = Known(people, people[parent].FirstParent);
            grandparents[index * 2 + 1] = Known(people, people[parent].SecondParent);
        }

        var brothersAndSisters = people.Values
            .Where(other => other.Guid != focus && SharesParent(other, person))
            .OrderByDescending(other => other.Days)
            .Take(SiblingSlots)
            .ToArray();
        for (var index = 0; index < brothersAndSisters.Length; index++) siblings[index] = brothersAndSisters[index].Guid;

        var offspring = people.Values
            .Where(other => other.FirstParent == focus || other.SecondParent == focus)
            .OrderBy(other => other.Dead)
            .ThenByDescending(other => other.Days)
            .Take(ChildSlots)
            .ToArray();
        var first = (ChildSlots - offspring.Length) / 2;
        if (offspring.Length == 1) children[OnlyChildSlot] = offspring[0].Guid;
        else for (var index = 0; index < offspring.Length; index++) children[first + index] = offspring[index].Guid;

        var partner = offspring
            .Select(child => child.FirstParent == focus ? child.SecondParent : child.FirstParent)
            .Where(other => other != 0 && other != focus && people.ContainsKey(other))
            .GroupBy(other => other)
            .OrderByDescending(group => group.Count())
            .Select(group => group.Key)
            .FirstOrDefault();
        return new TreeSlots(focus, grandparents, parents, siblings, partner, children);
    }

    private static uint? Known(Dictionary<uint, Person> people, uint guid) =>
        guid != 0 && people.ContainsKey(guid) ? guid : null;

    private static bool SharesParent(Person first, Person second) =>
        (first.FirstParent != 0 && (first.FirstParent == second.FirstParent || first.FirstParent == second.SecondParent))
        || (first.SecondParent != 0 && (first.SecondParent == second.FirstParent || first.SecondParent == second.SecondParent));
}

public sealed partial class GenerationsPlugin
{
    internal const string TreePanel = "family-tree";
    private const string TitleBinding = "title";
    private const string ShowTreeCommand = "show-tree";
    private const string FocusPrefix = "focus-";
    private const string Shown = "1";
    private uint treeFocus;
    private TreeSlots? treeSlots;

    public void OnClientCommand(string command, string? payload)
    {
        if (command != ShowTreeCommand) return;
        var lot = context.Simulation;
        var selected = lot.AllSims.FirstOrDefault(sim => sim.ObjectId == lot.SelectedSimId && sim.Household);
        if (selected is null || selected.Guid == 0) return;
        var people = PeopleStore.Read(context.NeighborhoodValues);
        if (!people.ContainsKey(selected.Guid)) return;
        treeFocus = selected.Guid;
        FillTree(people);
        context.ShowPanel(TreePanel);
    }

    private bool RefocusTree(string action)
    {
        if (!action.StartsWith(FocusPrefix, StringComparison.Ordinal) || treeSlots is not { } slots) return false;
        var slot = action[FocusPrefix.Length..];
        var index = slot.Length > 0 && char.IsAsciiDigit(slot[^1]) ? slot[^1] - '0' : 0;
        var target = slot[0] switch
        {
            'g' => slots.Grandparents.ElementAtOrDefault(index),
            'p' => slots.Parents.ElementAtOrDefault(index),
            's' => slots.Siblings.ElementAtOrDefault(index),
            'c' => slots.Children.ElementAtOrDefault(index),
            'm' => slots.Partner == 0 ? null : slots.Partner,
            _ => null,
        };
        if (target is not { } guid) return false;
        treeFocus = guid;
        FillTree(PeopleStore.Read(context.NeighborhoodValues));
        return true;
    }

    private void FillTree(Dictionary<uint, Person> people)
    {
        var slots = treeSlots = FamilyTree.Arrange(people, treeFocus);
        context.SetPanelValue(TreePanel, TitleBinding, Words.FamilyTree);
        void Face(string binding, uint? guid) =>
            context.SetPanelPortrait(TreePanel, binding, guid ?? 0, guid is { } known ? Describe(people[known]) : null);
        void Line(string binding, bool visible) => context.SetPanelValue(TreePanel, binding, visible ? Shown : string.Empty);

        Face("focus", people.ContainsKey(slots.Focus) ? slots.Focus : null);
        Face("m", slots.Partner == 0 ? null : slots.Partner);
        for (var index = 0; index < FamilyTree.GrandparentSlots; index++) Face($"g{index}", slots.Grandparents[index]);
        for (var index = 0; index < FamilyTree.ParentSlots; index++)
        {
            Face($"p{index}", slots.Parents[index]);
            Line($"lp{index}", slots.Parents[index] is not null);
            Line($"lg{index}", slots.Grandparents[index * 2] is not null || slots.Grandparents[index * 2 + 1] is not null);
            Line($"lg{index}a", slots.Grandparents[index * 2] is not null);
            Line($"lg{index}b", slots.Grandparents[index * 2 + 1] is not null);
        }
        Line("lparents", slots.Parents.Any(parent => parent is not null));
        for (var index = 0; index < FamilyTree.SiblingSlots; index++)
        {
            Face($"s{index}", slots.Siblings[index]);
            Line($"ls{index}", slots.Siblings[index] is not null);
        }
        var firstChild = Array.FindIndex(slots.Children, child => child is not null);
        var lastChild = Array.FindLastIndex(slots.Children, child => child is not null);
        Line("lm", slots.Partner != 0);
        Line("lchildren", firstChild >= 0);
        for (var index = 0; index <= FamilyTree.OnlyChildSlot; index++)
        {
            Face($"c{index}", slots.Children[index]);
            Line($"lc{index}", slots.Children[index] is not null);
            if (index < FamilyTree.ChildSlots - 1) Line($"lb{index}", index >= firstChild && index < lastChild);
        }
    }

    private string Describe(Person person) =>
        $"{person.Name}\n{(person.Dead ? Words.DiedAt(person.Days) : AgeLabel(person))}";

    private string AgeLabel(Person person)
    {
        var words = Words;
        var stage = person.Child ? words.Child : person.Elder ? words.Elder : words.Adult;
        return !Aging ? stage : words.Age.Replace("{stage}", stage)
            .Replace("{days}", words.Count(person.Days));
    }
}
