using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Localization;

namespace Slotter.Bookings;

/// <summary>A field of the central list with the groups and resources that use it, each sorted by name.</summary>
public sealed record BookingFieldSummary(int Id, string Name, string Label, BookingAttributeType Type, BookingFieldPhase Phase, BookingFieldFilledBy FilledBy,
    IReadOnlyList<string> Groups, IReadOnlyList<string> Resources);

/// <summary>
/// Manages the central list of booking fields. Pages guard access with <see cref="Permissions.ManageResources"/>; changes are recorded in the
/// event log. Groups and resources assign the fields (see <see cref="BookingFieldAssignment"/>).
/// </summary>
public sealed class BookingFieldService(IDbContextFactory<ApplicationDbContext> dbFactory, IEventRecorder events)
{
    /// <summary>All fields sorted by name, with the groups and resources using them.</summary>
    public async Task<List<BookingFieldSummary>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var fields = await db.BookingFields.AsNoTracking().ToListAsync(ct);
        var usage = await UsageAsync(db, null, ct);
        return fields
            .OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(f => Summary(f, usage.GetValueOrDefault(f.Id)))
            .ToList();
    }

    /// <summary>One field with the groups and resources using it, or null.</summary>
    public async Task<(BookingField Field, BookingFieldSummary Summary)?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.BookingFields.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, ct) is not { } field)
        {
            return null;
        }

        var usage = await UsageAsync(db, id, ct);
        return (field, Summary(field, usage.GetValueOrDefault(id)));
    }

    /// <summary>Creates (<see cref="BookingField.Id"/> = 0) or updates a field; the change applies to every group and resource using it.</summary>
    public async Task<ResourceResult> SaveAsync(ClaimsPrincipal actor, BookingField input, CancellationToken ct = default)
    {
        if (BookingFieldRules.NormalizeAndValidate(input) is { Count: > 0 } codes)
        {
            return new ResourceResult(ResourceFields.Issues(codes.Select(c => new BookingFieldIssue(0, c))).ToList());
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await IsDuplicateAsync(db, input.NormalizedName, input.Id, ct))
        {
            return new ResourceResult(ResourceFields.Issues([new BookingFieldIssue(0, ResourceIssueCodes.FieldNameDuplicate, input.Name)]).ToList());
        }

        BookingField entity;
        if (input.Id == 0)
        {
            entity = new BookingField();
            db.BookingFields.Add(entity);
        }
        else if (await db.BookingFields.FirstOrDefaultAsync(f => f.Id == input.Id, ct) is { } existing)
        {
            entity = existing;
        }
        else
        {
            return ResourceResult.Fail(ResourceIssueCodes.FieldNotFound);
        }

        (entity.Name, entity.NormalizedName, entity.Label, entity.Type, entity.MaxLength, entity.Choices, entity.Url, entity.Phase, entity.FilledBy) =
            (input.Name, input.NormalizedName, input.Label, input.Type, input.MaxLength, [.. input.Choices], input.Url, input.Phase, input.FilledBy);
        if (entity.Type == BookingAttributeType.Checklist)
        {
            // A checklist cannot be required (see BookingField.Required).
            await db.BookingFieldAssignments.Where(a => a.FieldId == entity.Id && a.Required)
                .ForEachAsync(a => a.Required = false, ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, input.Id == 0 ? EventTypes.Resources.FieldCreated : EventTypes.Resources.FieldChanged, entity);
        return new ResourceResult([], entity.Id);
    }

    /// <summary>
    /// Deletes a field. Rejected with the localized group and resource names while it is assigned. Stored answers keep their label and value.
    /// </summary>
    public async Task<ResourceResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        // The write lock taken with the transaction keeps groups and resources from assigning the field between the check and the delete.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await db.BookingFields.FirstOrDefaultAsync(f => f.Id == id, ct) is not { } field)
        {
            return ResourceResult.Fail(ResourceIssueCodes.FieldNotFound);
        }

        if ((await UsageAsync(db, id, ct)).TryGetValue(id, out var used))
        {
            return ResourceResult.Fail(ResourceIssueCodes.FieldInUse, ResourceFields.General, field.Name,
                string.Join(", ", used.Groups.Concat(used.Resources)));
        }

        db.BookingFields.Remove(field);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await RecordAsync(actor, EventTypes.Resources.FieldDeleted, field);
        return new ResourceResult([]);
    }

    /// <summary>
    /// Error at the first row of <paramref name="assignments"/> whose field does not exist or whose new field has a name already used,
    /// otherwise null. Clears "required" of assigned checklists.
    /// </summary>
    internal static async Task<ResourceResult?> CheckAssignmentsAsync(ApplicationDbContext db, IReadOnlyList<BookingFieldAssignment> assignments,
        CancellationToken ct)
    {
        for (var i = 0; i < assignments.Count; i++)
        {
            if (assignments[i].Field is { Id: 0 } created && await IsDuplicateAsync(db, created.NormalizedName, 0, ct))
            {
                return new ResourceResult(ResourceFields.Issues([new BookingFieldIssue(i, ResourceIssueCodes.FieldNameDuplicate, created.Name)]).ToList());
            }
        }

        var ids = assignments.Where(a => a.FieldId != 0).Select(a => a.FieldId).Distinct().ToList();
        var types = await db.BookingFields.Where(f => ids.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Type, ct);
        for (var i = 0; i < assignments.Count; i++)
        {
            var a = assignments[i];
            if (a.FieldId == 0)
            {
                continue;
            }

            if (!types.TryGetValue(a.FieldId, out var type))
            {
                return ResourceResult.Fail(ResourceIssueCodes.FieldNotFound, ResourceFields.BookingField(i));
            }

            if (type == BookingAttributeType.Checklist)
            {
                a.Required = false;
            }
        }

        return null;
    }

    /// <summary>New fields of <paramref name="assignments"/> (id 0), to record with <see cref="RecordCreatedAsync"/> after saving.</summary>
    internal static List<BookingField> NewFields(IEnumerable<BookingFieldAssignment> assignments) =>
        assignments.Select(a => a.Field).OfType<BookingField>().Where(f => f.Id == 0).ToList();

    /// <summary>Records the creation of fields saved with the assignments of a group or resource.</summary>
    internal static async Task RecordCreatedAsync(IEventRecorder events, ClaimsPrincipal actor, IEnumerable<BookingField> created)
    {
        foreach (var field in created)
        {
            await events.RecordAsync(FieldEvent(actor, EventTypes.Resources.FieldCreated, field));
        }
    }

    private static BookingFieldSummary Summary(BookingField f, (List<string> Groups, List<string> Resources)? usage) =>
        new(f.Id, f.Name, f.Label, f.Type, f.Phase, f.FilledBy, usage?.Groups ?? [], usage?.Resources ?? []);

    /// <summary>Localized names of the groups and resources per field, for one field or all.</summary>
    private static async Task<Dictionary<int, (List<string> Groups, List<string> Resources)>> UsageAsync(ApplicationDbContext db, int? fieldId,
        CancellationToken ct)
    {
        var query = db.BookingFieldAssignments.AsNoTracking();
        if (fieldId is { } id)
        {
            query = query.Where(a => a.FieldId == id);
        }

        var groups = await query.Where(a => a.ResourceGroupId != null)
            .Join(db.ResourceGroups, a => a.ResourceGroupId, g => g.Id, (a, g) => new { a.FieldId, g.Name, g.Translations })
            .ToListAsync(ct);
        var resources = await query.Where(a => a.ResourceId != null)
            .Join(db.Resources, a => a.ResourceId, r => r.Id, (a, r) => new { a.FieldId, r.Name, r.Translations })
            .ToListAsync(ct);
        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var comparer = StringComparer.CurrentCultureIgnoreCase;
        return groups.Select(g => g.FieldId).Concat(resources.Select(r => r.FieldId)).Distinct().ToDictionary(f => f, f => (
            groups.Where(g => g.FieldId == f).Select(g => Localized.Name(g.Name, g.Translations, language)).Order(comparer).ToList(),
            resources.Where(r => r.FieldId == f).Select(r => Localized.Name(r.Name, r.Translations, language)).Order(comparer).ToList()));
    }

    private static Task<bool> IsDuplicateAsync(ApplicationDbContext db, string normalizedName, int id, CancellationToken ct) =>
        db.BookingFields.AnyAsync(f => f.NormalizedName == normalizedName && f.Id != id, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string type, BookingField field) => events.RecordAsync(FieldEvent(actor, type, field));

    private static EventRecord FieldEvent(ClaimsPrincipal actor, string type, BookingField field) =>
        new(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.BookingField, field.Id.ToString(CultureInfo.InvariantCulture), field.Name));
}
