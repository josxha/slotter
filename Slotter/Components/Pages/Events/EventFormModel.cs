using Slotter.Time;
using Slotter.Bookings;
using Slotter.Components.Shared;
using Slotter.Events;
using Slotter.Localization;

namespace Slotter.Components.Pages.Events;

/// <summary>Fields the event form and the event template form share; the period (dates or duration) stays with each page.</summary>
public sealed class EventFormModel
{
    public string? Name { get; set; }

    public string? Description { get; set; }

    /// <summary>Translations of name and description by culture.</summary>
    public Dictionary<string, ContentTranslation> Translations { get; set; } = [];

    public int? Places { get; set; }

    public decimal? Fee { get; set; }

    public BookingPerson? Responsible { get; set; }

    public HashSet<int> Uses { get; set; } = [];

    public HashSet<int> Blocks { get; set; } = [];

    /// <summary>Instances per selection and resource; missing = all.</summary>
    public Dictionary<(EventResourceMode Mode, int ResourceId), int> Instances { get; set; } = [];

    public bool RegistrationEnabled { get; set; }

    public EventRegistrationAccess Access { get; set; }

    public IReadOnlyCollection<string> AccessRoles { get; set; } = [];

    public IReadOnlyCollection<string> CompletionRoles { get; set; } = [];

    public List<FieldModel> Questions { get; set; } = [];

    /// <summary>Minimum number of participants; null = none.</summary>
    public int? MinimumParticipants { get; set; }

    /// <summary>Amount of the deadline before the start.</summary>
    public int? MinimumLeadAmount { get; set; }

    public TimeUnit MinimumLeadUnit { get; set; } = TimeUnit.Days;

    /// <summary>Quiz participants must have passed; null = none.</summary>
    public int? RequiredQuizId { get; set; }

    /// <summary>Budget of the event; templates have none.</summary>
    public int? BudgetId { get; set; }

    public static EventFormModel From(EventSummary ev)
    {
        var model = From(ev.Name, ev.Description, ev.Translations, ev.Places, ev.Fee, ev.Responsible, ev.Resources, ev.RegistrationEnabled, ev.RegistrationAccess,
            ev.RegistrationRoleIds, ev.CompletionRoleIds, ev.Questions);
        model.BudgetId = ev.BudgetId;
        model.RequiredQuizId = ev.RequiredQuizId;
        model.SetMinimum(ev.MinimumParticipants, ev.MinimumLead);
        return model;
    }

    /// <summary>
    /// The values of a new event, e.g. from <see cref="EventTemplateSummary.NewEvent"/>; <paramref name="responsible"/> is the person of
    /// <see cref="EventInput.ResponsibleUserId"/>.
    /// </summary>
    public static EventFormModel From(EventInput input, BookingPerson? responsible)
    {
        var registration = input.Registration ?? EventRegistrationInput.Off;
        var model = new EventFormModel
        {
            Name = input.Name,
            Description = input.Description,
            Translations = new Dictionary<string, ContentTranslation>(input.Translations),
            Places = input.Places,
            Fee = input.Fee,
            Responsible = responsible,
            Uses = input.Resources.Where(r => r.Mode == EventResourceMode.Use).Select(r => r.ResourceId).ToHashSet(),
            Blocks = input.Resources.Where(r => r.Mode == EventResourceMode.Block).Select(r => r.ResourceId).ToHashSet(),
            Instances = input.Resources.Where(r => r.Instances is not null).ToDictionary(r => (r.Mode, r.ResourceId), r => r.Instances!.Value),
            RegistrationEnabled = registration.Enabled,
            Access = registration.Access,
            AccessRoles = (registration.RoleIds ?? []).ToList(),
            CompletionRoles = (registration.CompletionRoleIds ?? []).ToList(),
            Questions = (registration.Questions ?? []).Select(FieldModel.From).ToList(),
            RequiredQuizId = registration.RequiredQuizId,
        };
        model.SetMinimum(registration.MinimumParticipants, registration.MinimumLead);
        return model;
    }

    public static EventFormModel From(EventTemplateSummary t)
    {
        var model = From(t.Name, t.Description, t.Translations, t.Places, t.Fee, null, t.Resources, t.RegistrationEnabled, t.RegistrationAccess,
            t.RegistrationRoleIds, t.CompletionRoleIds, t.Questions);
        model.SetMinimum(t.MinimumParticipants, t.MinimumLead);
        model.RequiredQuizId = t.RequiredQuizId;
        return model;
    }

    private void SetMinimum(int? minimum, EventLead? lead)
    {
        MinimumParticipants = minimum;
        MinimumLeadAmount = lead?.Amount;
        MinimumLeadUnit = lead?.Unit ?? TimeUnit.Days;
    }

    private static EventFormModel From(string name, string? description, IReadOnlyDictionary<string, ContentTranslation> translations, int? places, decimal? fee, BookingPerson? responsible,
        IReadOnlyList<EventResourceSummary> resources, bool registrationEnabled, EventRegistrationAccess access, IReadOnlyList<string> accessRoles,
        IReadOnlyList<string> completionRoles, IReadOnlyList<EventQuestion> questions) => new()
    {
        Name = name,
        Description = description,
        Translations = new Dictionary<string, ContentTranslation>(translations),
        Places = places,
        Fee = fee,
        Responsible = responsible,
        Uses = resources.Where(r => r.Mode == EventResourceMode.Use).Select(r => r.ResourceId).ToHashSet(),
        Blocks = resources.Where(r => r.Mode == EventResourceMode.Block).Select(r => r.ResourceId).ToHashSet(),
        Instances = resources.Where(r => r.Instances is not null).ToDictionary(r => (r.Mode, r.ResourceId), r => r.Instances!.Value),
        RegistrationEnabled = registrationEnabled,
        Access = access,
        AccessRoles = accessRoles.ToList(),
        CompletionRoles = completionRoles.ToList(),
        Questions = questions.Select(FieldModel.From).ToList(),
    };

    public List<EventResourceInput> ResourceInputs() =>
        Uses.Select(id => new EventResourceInput(id, EventResourceMode.Use, InstancesOf(EventResourceMode.Use, id)))
            .Concat(Blocks.Select(id => new EventResourceInput(id, EventResourceMode.Block, InstancesOf(EventResourceMode.Block, id))))
            .ToList();

    /// <summary>The registration settings; without registration the minimum is dropped (the form hides it).</summary>
    public EventRegistrationInput RegistrationInput() =>
        new(RegistrationEnabled, Access, AccessRoles.ToList(), CompletionRoles.ToList(), Questions.Select(q => q.ToInput()).ToList(),
            RegistrationEnabled ? MinimumParticipants : null,
            RegistrationEnabled && MinimumParticipants is not null && MinimumLeadAmount is { } amount ? new EventLead(amount, MinimumLeadUnit) : null,
            RegistrationEnabled ? RequiredQuizId : null);

    private int? InstancesOf(EventResourceMode mode, int id) => Instances.TryGetValue((mode, id), out var n) ? n : null;
}
