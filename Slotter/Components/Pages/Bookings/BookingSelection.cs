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
/// Resource selection of the booking wizard: one chip (a resource or "any of group"), the loaded resources with option values and,
/// for "any of group", the free resources at the start and the chosen one.
/// </summary>
public sealed class BookingSelection(IReadOnlyList<BookableResource> bookable)
{
    private readonly Dictionary<int, BookingResourceInput> inputs = [];

    public ChipKey? Selected { get; private set; }

    /// <summary>Free resources of the "any of group" at the start, sorted as loaded; null before a start is set.</summary>
    public IReadOnlyList<Resource>? Choices { get; private set; }

    /// <summary>The chosen resource of the "any of group".</summary>
    public int? Chosen { get; private set; }

    public int? AnyGroup => Selected?.GroupId;

    /// <summary>Resources of the group the user may book.</summary>
    public IEnumerable<int> Candidates(int groupId) => bookable.Where(r => r.GroupId == groupId).Select(r => r.Id);

    /// <summary>"Any of group" is offered for groups with at least two bookable resources.</summary>
    public bool OffersAny(int groupId) => Candidates(groupId).Skip(1).Any();

    /// <summary>Selects one chip, replacing the previous one; resources no longer needed and the choice are dropped.</summary>
    public void Select(ChipKey? key)
    {
        Selected = key;
        var needed = Needed().ToHashSet();
        foreach (var id in inputs.Keys.Where(id => !needed.Contains(id)).ToList())
        {
            inputs.Remove(id);
        }

        (Choices, Chosen) = (null, null);
    }

    /// <summary>Resources to load: the selected resource or the candidates of "any" that are not loaded yet.</summary>
    public IEnumerable<int> Missing() => Needed().Where(id => !inputs.ContainsKey(id)).ToList();

    public void Add(Resource resource) => inputs.TryAdd(resource.Id, new BookingResourceInput(resource));

    /// <summary>Loaded candidates for the start times: the selected resource, or the loaded resources of "any of group".</summary>
    public List<Resource> SlotCandidates() => Needed().Where(inputs.ContainsKey).Select(id => inputs[id].Resource).ToList();

    /// <summary>
    /// Sets the free resources at the chosen start (null: no start). A chosen resource that is still free stays chosen, otherwise the
    /// first free one is preselected.
    /// </summary>
    public void SetChoices(List<Resource>? free)
    {
        Choices = free;
        if (free is null || free.All(r => r.Id != Chosen))
        {
            Chosen = free is { Count: > 0 } ? free[0].Id : null;
        }
    }

    public void Choose(int resourceId)
    {
        if (Choices?.Any(r => r.Id == resourceId) == true)
        {
            Chosen = resourceId;
        }
    }

    /// <summary>"Any of group" has no free resource at the start.</summary>
    public bool HasEmptyChoice => AnyGroup is not null && Choices is { Count: 0 };

    /// <summary>The resource of the booking: the selected resource or the chosen resource of "any of group"; null while open.</summary>
    public BookingResourceInput? Input() =>
        (Selected?.ResourceId ?? Chosen) is { } id && inputs.TryGetValue(id, out var input) ? input : null;

    private IEnumerable<int> Needed() => Selected switch
    {
        { ResourceId: { } id } => [id],
        { GroupId: { } g } => Candidates(g),
        _ => [],
    };
}
