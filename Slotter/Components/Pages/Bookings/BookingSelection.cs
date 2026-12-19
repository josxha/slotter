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

    /// <summary>"Any of group": option id → value id of the options all candidates have, chosen before the duration.</summary>
    private readonly Dictionary<int, int?> sharedValues = [];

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
        sharedValues.Clear();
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

    /// <summary>
    /// The resource of the booking: the selected resource or the chosen resource of "any of group" with the values chosen before the
    /// duration; null while open.
    /// </summary>
    public BookingResourceInput? Input()
    {
        if ((Selected?.ResourceId ?? Chosen) is not { } id || !inputs.TryGetValue(id, out var input))
        {
            return null;
        }

        foreach (var (optionId, valueId) in sharedValues)
        {
            input.Values[optionId] = valueId;
        }

        return input;
    }

    /// <summary>
    /// Options asked right after the resource: all options of the selected resource, or for "any of group" the options every loaded
    /// candidate has (required if every candidate requires them).
    /// </summary>
    public IReadOnlyList<ResourceOptionAssignment> StepOptions()
    {
        if (Selected?.ResourceId is { } id)
        {
            return inputs.TryGetValue(id, out var input) ? input.Resource.Options.Where(a => a.Option is not null).ToList() : [];
        }

        var candidates = SlotCandidates();
        if (candidates.Count == 0)
        {
            return [];
        }

        return candidates[0].Options
            .Where(a => a.Option is not null && candidates.All(c => c.Options.Any(o => o.OptionId == a.OptionId)))
            .Select(a => new ResourceOptionAssignment
            {
                OptionId = a.OptionId,
                Option = a.Option,
                Required = candidates.All(c => c.Options.First(o => o.OptionId == a.OptionId).Required),
            })
            .ToList();
    }

    /// <summary>Selected values of <see cref="StepOptions"/>: the selected resource's values, or the shared values of "any of group".</summary>
    public Dictionary<int, int?> StepValues() =>
        Selected?.ResourceId is { } id ? inputs.TryGetValue(id, out var input) ? input.Values : [] : sharedValues;

    /// <summary>Every required option of <see cref="StepOptions"/> has a value.</summary>
    public bool StepComplete() => StepOptions().Where(a => a.Required).All(a => StepValues().GetValueOrDefault(a.OptionId) is not null);

    /// <summary>The selected value with booking rules among <see cref="StepOptions"/>, or null.</summary>
    public ResourceOptionValue? RuleValue()
    {
        var values = StepValues();
        return StepOptions()
            .SelectMany(a => a.Option!.Values)
            .FirstOrDefault(v => v.HasBookingRules && values.GetValueOrDefault(v.OptionId) == v.Id);
    }

    /// <summary>Options of the chosen resource of "any of group" that were not asked before the duration.</summary>
    public IReadOnlyList<ResourceOptionAssignment> RemainingOptions()
    {
        if (AnyGroup is null || Input() is not { } input)
        {
            return [];
        }

        // Values with booking rules would change the duration after the start time; they are only offered before the duration.
        var asked = StepOptions().Select(a => a.OptionId).ToHashSet();
        return input.Resource.Options
            .Where(a => a.Option is not null && !asked.Contains(a.OptionId))
            .Select(a => a.Option!.HasBookingRules
                ? new ResourceOptionAssignment
                {
                    OptionId = a.OptionId,
                    Required = a.Required,
                    Option = new ResourceOption { Id = a.Option.Id, Name = a.Option.Name, Values = a.Option.Values.Where(v => !v.HasBookingRules).ToList() },
                }
                : a)
            .ToList();
    }

    private IEnumerable<int> Needed() => Selected switch
    {
        { ResourceId: { } id } => [id],
        { GroupId: { } g } => Candidates(g),
        _ => [],
    };
}
