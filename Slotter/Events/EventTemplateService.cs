using Slotter.Localization;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Events;

/// <summary>Values of an event template to save. Templates have no responsible user; the user who creates an event is responsible.</summary>
public sealed record EventTemplateInput(
    string? Name,
    string? Description,
    int DurationMinutes,
    int? Places,
    decimal? Fee,
    IReadOnlyList<EventResourceInput> Resources,
    EventRegistrationInput? Registration = null)
{
    /// <summary>Translations of name and description by culture (see <see cref="Localization.ITranslatable"/>).</summary>
    public IReadOnlyDictionary<string, Localization.ContentTranslation> Translations { get; init; } = new Dictionary<string, Localization.ContentTranslation>();
}

/// <summary>An event template with names for list and forms. <see cref="Questions"/> are unsaved event questions for the event form.</summary>
public sealed record EventTemplateSummary(
    int Id,
    string Name,
    string? Description,
    int DurationMinutes,
    int? Places,
    decimal? Fee,
    IReadOnlyList<EventResourceSummary> Resources) : Localization.ITranslatable
{
    public Dictionary<string, Localization.ContentTranslation> Translations { get; init; } = [];

    public bool RegistrationEnabled { get; init; }

    public EventRegistrationAccess RegistrationAccess { get; init; }

    public IReadOnlyList<string> RegistrationRoleIds { get; init; } = [];

    public IReadOnlyList<string> CompletionRoleIds { get; init; } = [];

    public IReadOnlyList<EventQuestion> Questions { get; init; } = [];

    public int? MinimumParticipants { get; init; }

    public EventLead? MinimumLead { get; init; }

    public int? RequiredQuizId { get; init; }

    /// <summary>
    /// Values of a new event from this template starting at <paramref name="start"/>: end after the duration, <paramref name="creatorId"/>
    /// responsible. The caller may change any value; <see cref="EventService"/> checks them like any new event.
    /// </summary>
    public EventInput NewEvent(DateTime start, string creatorId) =>
        new(Name, Description, start, start.AddMinutes(DurationMinutes), Places, Fee, creatorId,
            Resources.Select(r => new EventResourceInput(r.ResourceId, r.Mode, r.Instances)).ToList(),
            new EventRegistrationInput(RegistrationEnabled, RegistrationAccess, RegistrationRoleIds, CompletionRoleIds,
                Questions.Select(q => new EventQuestionInput(q.Label, q.Type, q.Required, q.MaxLength, q.Choices, q.Url)).ToList(),
                MinimumParticipants, MinimumLead, RequiredQuizId))
        {
            Translations = Localization.Localized.Copy(Translations),
        };
}

/// <summary>
/// Manages event templates. Reading needs "Manage events" or "Manage event templates", saving and deleting "Manage event templates".
/// Fields are checked like those of an event (<see cref="EventService.ValidateFields"/>) without period; events created from a template
/// are saved through <see cref="EventService"/> like any new event.
/// </summary>
public sealed class EventTemplateService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events,
    IOptions<Configuration.AppOptions> app)
{
    /// <summary>All templates by name; null without permission.</summary>
    public async Task<List<EventTemplateSummary>?> GetAllAsync(ClaimsPrincipal actor, CancellationToken ct = default)
    {
        if (!await MayReadAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return (await SummariesAsync(db, db.EventTemplates.AsNoTracking(), ct))
            .OrderBy(t => t.LocalName(), StringComparer.CurrentCultureIgnoreCase).ThenBy(t => t.Id).ToList();
    }

    /// <summary>The template, or null if it does not exist or the actor lacks permission.</summary>
    public async Task<EventTemplateSummary?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayReadAsync(actor, ct))
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return (await SummariesAsync(db, db.EventTemplates.AsNoTracking().Where(t => t.Id == id), ct)).FirstOrDefault();
    }

    /// <summary>Creates (<paramref name="id"/> null) or changes a template. The result never has conflicts.</summary>
    public async Task<EventResult> SaveAsync(ClaimsPrincipal actor, int? id, EventTemplateInput input, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return EventResult.Fail(EventProblemCode.NotAllowed);
        }

        var problems = Validate(input);
        var (translations, translationProblems) = EventService.NormalizeTranslations(input.Translations, app.Value.ContentLanguage);
        problems.AddRange(translationProblems);
        if (problems.Count > 0)
        {
            return new EventResult(problems, []);
        }

        var actorId = UserId(actor);
        var registration = input.Registration ?? EventRegistrationInput.Off;
        var resourceIds = input.Resources.Select(r => r.ResourceId).Distinct().ToList();
        EventTemplate entity;
        Dictionary<string, List<string>>? before = null;
        List<string> changedFields = [];
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var byId = await db.Resources.Where(r => resourceIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
            if (byId.Count != resourceIds.Count)
            {
                return EventResult.Fail(EventProblemCode.ResourceNotFound, EventFields.Resources);
            }

            // Members are not bookable: an event made from the template could not use them (as EventService rejects them).
            problems.AddRange(input.Resources.Where(r => r.Mode == EventResourceMode.Use && !byId[r.ResourceId].IsBookable)
                .Select(r => byId[r.ResourceId].LocalName()).Distinct()
                .Select(name => new EventProblem(EventProblemCode.Resource, EventFields.Resources, name,
                    new BookingProblem(BookingProblemCode.ResourceRule, name, new BookingIssue(BookingViolation.NotBookable)))));
            problems.AddRange(EventService.InstanceProblems(input.Resources, byId));
            var accessRoleIds = EventService.AccessRoleIds(registration);
            if (accessRoleIds.Count > 0 && await db.Roles.CountAsync(r => accessRoleIds.Contains(r.Id), ct) != accessRoleIds.Count)
            {
                problems.Add(new EventProblem(EventProblemCode.RoleNotFound, EventFields.RegistrationAccess));
            }

            if (await EventService.QuizProblemAsync(db, registration, ct) is { } quizProblem)
            {
                problems.Add(quizProblem);
            }

            if (id is { } existingId)
            {
                var loaded = await db.EventTemplates.Include(t => t.Resources).ThenInclude(r => r.Resource)
                    .Include(t => t.RegistrationRoles).Include(t => t.CompletionRoles).Include(t => t.Questions).AsSplitQuery()
                    .FirstOrDefaultAsync(t => t.Id == existingId, ct);
                if (loaded is null)
                {
                    return EventResult.Fail(EventProblemCode.NotFound);
                }

                entity = loaded;
                before = Snapshot(loaded, await RoleNamesAsync(db, ct));
            }
            else
            {
                entity = new EventTemplate();
            }

            // Like an event, but without responsible user: only added completion roles must be held by the saver.
            problems.AddRange(await EventService.CompletionRoleProblemsAsync(db, actorId, responsibleId: null,
                storedRoles: id is null ? [] : entity.CompletionRoles.Select(r => r.RoleId).ToHashSet(), responsibleChanged: false, registration, ct));
            if (problems.Count > 0)
            {
                return new EventResult(problems, []);
            }

            entity.Name = input.Name!.Trim();
            entity.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
            entity.Translations = translations;
            entity.DurationMinutes = input.DurationMinutes;
            entity.Places = input.Places;
            entity.Fee = input.Fee;
            entity.ChangedAt = clock.UtcNow;
            ApplyRegistration(entity, registration, accessRoleIds);
            entity.Resources.RemoveAll(e => !input.Resources.Any(r => r.ResourceId == e.ResourceId && r.Mode == e.Mode));
            foreach (var r in input.Resources)
            {
                var row = entity.Resources.FirstOrDefault(e => e.ResourceId == r.ResourceId && e.Mode == r.Mode);
                if (row is null)
                {
                    row = new EventTemplateResource { ResourceId = r.ResourceId, Mode = r.Mode };
                    entity.Resources.Add(row);
                }

                (row.Instances, row.Resource) = (r.Instances, byId[r.ResourceId]);
            }

            if (id is null)
            {
                db.EventTemplates.Add(entity);
            }
            else
            {
                changedFields = ChangedFields(before!, Snapshot(entity, await RoleNamesAsync(db, ct)));
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        if (id is null)
        {
            await RecordAsync(actor, EventTypes.Resources.EventTemplateCreated, entity, null, ct);
        }
        else if (changedFields.Count > 0)
        {
            await RecordAsync(actor, EventTypes.Resources.EventTemplateChanged, entity, changedFields, ct);
        }

        return new EventResult([], [], entity.Id);
    }

    /// <summary>Deletes a template; events created from it are not affected.</summary>
    public async Task<EventResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (!await MayManageAsync(actor, ct))
        {
            return EventResult.Fail(EventProblemCode.NotAllowed);
        }

        EventTemplate? entity;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            entity = await db.EventTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);
            if (entity is null)
            {
                return EventResult.Fail(EventProblemCode.NotFound);
            }

            db.EventTemplates.Remove(entity);
            await db.SaveChangesAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Resources.EventTemplateDeleted, entity, null, ct);
        return new EventResult([], [], id);
    }

    /// <summary>Field problems that need no database: those of an event without period, and the duration.</summary>
    public static List<EventProblem> Validate(EventTemplateInput input)
    {
        var problems = EventService.ValidateFields(input.Name, input.Description, input.Places, input.Fee, input.Resources, input.Registration);
        if (input.DurationMinutes is < 1 or > EventTemplate.MaxDurationMinutes)
        {
            problems.Add(new EventProblem(EventProblemCode.DurationOutOfRange, EventFields.Duration));
        }

        return problems;
    }

    /// <summary>Copies the settings to <paramref name="template"/> like <see cref="EventService"/> does for events.</summary>
    private static void ApplyRegistration(EventTemplate template, EventRegistrationInput registration, List<string> accessRoleIds)
    {
        template.RegistrationEnabled = registration.Enabled;
        template.RegistrationAccess = registration.Enabled ? registration.Access : EventRegistrationAccess.AllUsers;
        var (minimum, lead) = EventService.Minimum(registration);
        (template.MinimumParticipants, template.MinimumLeadAmount, template.MinimumLeadUnit) = (minimum, lead?.Amount, lead?.Unit);
        template.RequiredQuizId = EventService.RequiredQuizId(registration);
        var completionRoleIds = EventService.CompletionRoleIds(registration);
        template.CompletionRoles.RemoveAll(r => !completionRoleIds.Contains(r.RoleId));
        foreach (var roleId in completionRoleIds.Where(id => template.CompletionRoles.All(r => r.RoleId != id)))
        {
            template.CompletionRoles.Add(new EventTemplateCompletionRole { RoleId = roleId });
        }

        template.RegistrationRoles.RemoveAll(r => !accessRoleIds.Contains(r.RoleId));
        foreach (var roleId in accessRoleIds.Where(id => template.RegistrationRoles.All(r => r.RoleId != id)))
        {
            template.RegistrationRoles.Add(new EventTemplateRegistrationRole { RoleId = roleId });
        }

        var questions = registration.Enabled ? registration.Questions ?? [] : [];
        template.Questions.Clear();
        for (var i = 0; i < questions.Count; i++)
        {
            var q = questions[i];
            template.Questions.Add(new EventTemplateQuestion
            {
                Position = i + 1,
                Label = q.Label!.Trim(),
                Type = q.Type,
                Required = q.Required,
                MaxLength = q.Type == BookingAttributeType.Text ? q.MaxLength ?? BookingAttributeDefinition.DefaultMaxLength : BookingAttributeDefinition.DefaultMaxLength,
                Choices = q.Type == BookingAttributeType.Select ? EventService.CleanChoices(q.Choices) : [],
                Url = BookingAttributeRules.Clean(q.Url),
            });
        }
    }

    /// <summary>Start of the period a template gets for comparing; any date works, only the duration counts.</summary>
    private static readonly DateTime CompareStart = new(2000, 1, 3, 0, 0, 0, DateTimeKind.Unspecified);

    /// <summary>The template as an unsaved event, so its fields compare like those of an event (<see cref="EventHistory"/>).</summary>
    private static Event AsEvent(EventTemplate t) => new()
    {
        Name = t.Name,
        Description = t.Description,
        Start = CompareStart,
        End = CompareStart.AddMinutes(t.DurationMinutes),
        Places = t.Places,
        Fee = t.Fee,
        Resources = t.Resources.Select(r => new EventResource { ResourceId = r.ResourceId, Resource = r.Resource, Mode = r.Mode, Instances = r.Instances })
            .ToList(),
        RegistrationEnabled = t.RegistrationEnabled,
        RegistrationAccess = t.RegistrationAccess,
        MinimumParticipants = t.MinimumParticipants,
        MinimumLeadAmount = t.MinimumLeadAmount,
        MinimumLeadUnit = t.MinimumLeadUnit,
        RequiredQuizId = t.RequiredQuizId,
        RegistrationRoles = t.RegistrationRoles.Select(r => new EventRegistrationRole { RoleId = r.RoleId }).ToList(),
        CompletionRoles = t.CompletionRoles.Select(r => new EventCompletionRole { RoleId = r.RoleId }).ToList(),
        Questions = t.Questions.Select(ToEventQuestion).ToList(),
    };

    private static EventQuestion ToEventQuestion(EventTemplateQuestion q) => new()
    {
        Position = q.Position, Label = q.Label, Type = q.Type, Required = q.Required, MaxLength = q.MaxLength, Choices = q.Choices.ToList(), Url = q.Url,
    };

    private static Dictionary<string, List<string>> Snapshot(EventTemplate t, IReadOnlyDictionary<string, string> roleNames) =>
        EventHistory.Snapshot(AsEvent(t), null, roleNames);

    /// <summary>Names of the changed fields; the interval of a template is its duration.</summary>
    private static List<string> ChangedFields(Dictionary<string, List<string>> before, Dictionary<string, List<string>> after) =>
        EventHistory.Compare(before, after).Select(f => f.Field == EventHistory.Interval ? EventFields.Duration : f.Field).ToList();

    private Task RecordAsync(ClaimsPrincipal actor, string type, EventTemplate template, List<string>? changes, CancellationToken ct)
    {
        Dictionary<string, string>? details = changes is null ? null : new() { [EventDetailKeys.Changes] = string.Join(", ", changes) };
        return events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.EventTemplate, template.Id.ToString(CultureInfo.InvariantCulture), template.Name), details), ct);
    }

    private static async Task<Dictionary<string, string>> RoleNamesAsync(ApplicationDbContext db, CancellationToken ct) =>
        await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name ?? r.Id, ct);

    private static async Task<List<EventTemplateSummary>> SummariesAsync(ApplicationDbContext db, IQueryable<EventTemplate> query,
        CancellationToken ct)
    {
        var list = await query.Include(t => t.Resources).ThenInclude(r => r.Resource)
            .Include(t => t.RegistrationRoles).Include(t => t.CompletionRoles).Include(t => t.Questions).AsSplitQuery().ToListAsync(ct);
        return list.Select(t => new EventTemplateSummary(t.Id, t.Name, t.Description, t.DurationMinutes, t.Places, t.Fee,
                t.Resources.OrderBy(r => r.Resource!.LocalName(), StringComparer.CurrentCultureIgnoreCase)
                    .Select(r => new EventResourceSummary(r.ResourceId, r.Resource!.LocalName(), r.Mode, r.Instances, r.Resource.Instances)).ToList())
            {
                Translations = t.Translations,
                RegistrationEnabled = t.RegistrationEnabled,
                RegistrationAccess = t.RegistrationAccess,
                RegistrationRoleIds = t.RegistrationRoles.Select(r => r.RoleId).Order(StringComparer.Ordinal).ToList(),
                CompletionRoleIds = t.CompletionRoles.Select(r => r.RoleId).Order(StringComparer.Ordinal).ToList(),
                Questions = t.Questions.OrderBy(q => q.Position).Select(ToEventQuestion).ToList(),
                MinimumParticipants = t.MinimumParticipants,
                MinimumLead = t.MinimumLead,
                RequiredQuizId = t.RequiredQuizId,
            })
            .ToList();
    }

    private async Task<bool> MayReadAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && (await permissions.HasPermissionAsync(userId, Permissions.ManageEvents, ct)
            || await permissions.HasPermissionAsync(userId, Permissions.ManageEventTemplates, ct));

    private async Task<bool> MayManageAsync(ClaimsPrincipal actor, CancellationToken ct) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId
        && await permissions.HasPermissionAsync(userId, Permissions.ManageEventTemplates, ct);

    private static string UserId(ClaimsPrincipal actor) =>
        actor.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("The actor has no user id.");
}
