using Slotter.Bookables;
using Slotter.Bookings;

namespace Slotter.Components.Pages.Bookings;

/// <summary>A chip of the resource step: a single resource or "any of group".</summary>
public sealed record ChipKey(int? ResourceId, int? GroupId)
{
    public static ChipKey Resource(int id) => new(id, null);

    public static ChipKey AnyOf(int groupId) => new(null, groupId);
}

/// <summary>
/// Resource selection of the booking wizard: selected chips, loaded resources with option values and the chosen resource of each
/// "any of group". Single resources and "any" of the same group exclude each other.
/// </summary>
public sealed class BookingSelection(IReadOnlyList<BookableResource> bookable)
{
    private readonly Dictionary<int, BookingItemInput> inputs = [];
    private readonly Dictionary<int, int> chosen = [];
    private Dictionary<int, List<Resource>> choices = [];

    public IReadOnlyCollection<ChipKey> Selected { get; private set; } = [];

    /// <summary>Group id → free resources at the start, sorted as loaded.</summary>
    public IReadOnlyDictionary<int, List<Resource>> Choices => choices;

    /// <summary>Group id → chosen resource id.</summary>
    public IReadOnlyDictionary<int, int> Chosen => chosen;

    public IEnumerable<int> SingleResources => Selected.Where(k => k.ResourceId is not null).Select(k => k.ResourceId!.Value);

    public IEnumerable<int> AnyGroups => Selected.Where(k => k.GroupId is not null).Select(k => k.GroupId!.Value);

    /// <summary>Resources of the group the user may book.</summary>
    public IEnumerable<int> Candidates(int groupId) => bookable.Where(r => r.GroupId == groupId).Select(r => r.Id);

    /// <summary>"Any of group" is offered for groups with at least two bookable resources.</summary>
    public bool OffersAny(int groupId) => Candidates(groupId).Skip(1).Any();

    /// <summary>
    /// Sets the selected chips. A chip just selected wins over chips of the same group (any against single resources). Option values
    /// and choices of resources no longer needed are dropped.
    /// </summary>
    public void Select(IReadOnlyCollection<ChipKey> keys)
    {
        var next = keys.ToList();
        foreach (var added in next.Except(Selected).ToList())
        {
            if (added.GroupId is { } g)
            {
                next.RemoveAll(k => k.ResourceId is { } id && GroupOf(id) == g);
            }
            else if (added.ResourceId is { } id && GroupOf(id) is { } group)
            {
                next.Remove(ChipKey.AnyOf(group));
            }
        }

        Selected = next;
        var needed = Needed().ToHashSet();
        foreach (var id in inputs.Keys.Where(id => !needed.Contains(id)).ToList())
        {
            inputs.Remove(id);
        }

        var groups = AnyGroups.ToHashSet();
        foreach (var g in chosen.Keys.Where(g => !groups.Contains(g)).ToList())
        {
            chosen.Remove(g);
        }

        choices = choices.Where(c => groups.Contains(c.Key)).ToDictionary();
    }

    /// <summary>Resources to load: selected single resources and candidates of each "any" that are not loaded yet.</summary>
    public IEnumerable<int> Missing() => Needed().Where(id => !inputs.ContainsKey(id)).ToList();

    public void Add(Resource resource) => inputs.TryAdd(resource.Id, new BookingItemInput(resource));

    public Resource ResourceOf(int id) => inputs[id].Resource;

    /// <summary>Slot items: a single resource as its own candidate, "any of group" with its loaded candidates.</summary>
    public List<List<int>> SlotItems() =>
        SingleResources.Where(inputs.ContainsKey).Select(id => new List<int> { id })
            .Concat(AnyGroups.Select(g => Candidates(g).Where(inputs.ContainsKey).ToList()))
            .Where(i => i.Count > 0).ToList();

    /// <summary>
    /// Sets the free resources at the chosen start. A chosen resource that is still free stays chosen, otherwise the first free one is
    /// preselected.
    /// </summary>
    public void SetChoices(Dictionary<int, List<Resource>> free)
    {
        choices = free;
        foreach (var g in chosen.Keys.ToList())
        {
            if (choices.GetValueOrDefault(g) is not { } list || list.All(r => r.Id != chosen[g]))
            {
                chosen.Remove(g);
            }
        }

        foreach (var (g, list) in choices)
        {
            if (!chosen.ContainsKey(g) && list.Count > 0)
            {
                chosen[g] = list[0].Id;
            }
        }
    }

    public void Choose(int groupId, int resourceId)
    {
        if (choices.GetValueOrDefault(groupId)?.Any(r => r.Id == resourceId) == true)
        {
            chosen[groupId] = resourceId;
        }
    }

    /// <summary>Every "any of group" has a chosen resource.</summary>
    public bool AllChosen => AnyGroups.All(chosen.ContainsKey);

    /// <summary>An "any of group" has no free resource at the start.</summary>
    public bool HasEmptyChoice => AnyGroups.Any(g => choices.GetValueOrDefault(g) is { Count: 0 });

    /// <summary>The resources of the booking: single resources and the chosen resource of each "any of group".</summary>
    public List<BookingItemInput> RequestItems() =>
        SingleResources.Concat(AnyGroups.Where(chosen.ContainsKey).Select(g => chosen[g]))
            .Where(inputs.ContainsKey).Select(id => inputs[id]).ToList();

    private IEnumerable<int> Needed() => SingleResources.Concat(AnyGroups.SelectMany(Candidates)).Distinct();

    private int? GroupOf(int resourceId) => bookable.FirstOrDefault(r => r.Id == resourceId)?.GroupId;
}
