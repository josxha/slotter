using Slotter.Localization;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.Bookables;

public sealed record ResourceOptionValueSummary(string Name, decimal Price, PriceUnit PriceUnit, PriceMode PriceMode, bool UsableByAll, IReadOnlyList<string> Roles,
    int? SlotMinutes = null, int? MinDurationMinutes = null, EndRule? EndRule = null);

/// <summary>An option in the list: internal name, the name users see in the current UI language if it differs, values and usage.</summary>
public sealed record ResourceOptionSummary(int Id, string Name, string? DisplayName, IReadOnlyList<ResourceOptionValueSummary> Values, int ResourceCount);

/// <summary>
/// Manages options and their values. Pages guard access with <see cref="Permissions.ManageResources"/>;
/// changes are recorded in the event log.
/// </summary>
public sealed class ResourceOptionService(IDbContextFactory<ApplicationDbContext> dbFactory, IEventRecorder events,
    IOptions<Configuration.AppOptions> app)
{
    /// <summary>All options sorted by internal name, with values (in their order) and the number of resources using them.</summary>
    public async Task<List<ResourceOptionSummary>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var options = await db.ResourceOptions.AsNoTracking()
            .Include(o => o.Values).ThenInclude(v => v.Roles)
            .AsSplitQuery()
            .ToListAsync(ct);
        var counts = await db.ResourceOptionAssignments
            .GroupBy(a => a.OptionId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var roleNames = await db.Roles.AsNoTracking().ToDictionaryAsync(r => r.Id, r => r.Name ?? "", ct);
        return options
            .OrderBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(o => new ResourceOptionSummary(
                o.Id,
                o.Name,
                o.LocalName() is var shown && shown != o.Name ? shown : null,
                o.Values.OrderBy(v => v.Position).ThenBy(v => v.Id)
                    .Select(v => new ResourceOptionValueSummary(v.LocalName(), v.Price, v.PriceUnit, v.PriceMode, v.UsableByAll,
                        v.Roles.Select(r => roleNames.GetValueOrDefault(r.RoleId, "")).Order(StringComparer.CurrentCultureIgnoreCase).ToList(),
                        v.SlotMinutes, v.MinDurationMinutes, v.EndRule))
                    .ToList(),
                counts.GetValueOrDefault(o.Id)))
            .ToList();
    }

    /// <summary>One option with values (in their order) and value roles, or null.</summary>
    public async Task<ResourceOption?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var option = await db.ResourceOptions.AsNoTracking()
            .Include(o => o.Values).ThenInclude(v => v.Roles)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, ct);
        option?.Values.Sort(ResourceOptionValue.Compare);
        return option;
    }

    /// <summary>
    /// Creates (<see cref="ResourceOption.Id"/> = 0) or updates an option. Values keep their id when edited; removed values are deleted.
    /// </summary>
    public async Task<ResourceResult> SaveAsync(ClaimsPrincipal actor, ResourceOption input, CancellationToken ct = default)
    {
        var issues = ResourceOptionRules.NormalizeAndValidate(input);
        issues.AddRange(ResourceOptionRules.NormalizeTranslations(input, app.Value.ContentLanguage));
        if (issues.Count > 0)
        {
            return new ResourceResult(issues);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        // Checks and the save run in one transaction; the write lock (WriteLock) serializes writers.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (await IsDuplicateAsync(db, input, ct))
        {
            return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
        }

        if (input.Id != 0 && await ShownNameConflictAsync(db, input, ct) is { Count: > 0 } shownConflict)
        {
            // At the translation that clashes, else at the display name (also when the option is shown by its name).
            var culture = shownConflict[0].Clash.Culture;
            var field = input.Translations.TryGetValue(culture, out var t) && !string.IsNullOrEmpty(t.Name)
                ? $"{ResourceFields.DisplayName}:{culture}"
                : ResourceFields.DisplayName;
            return ResourceResult.Fail(ResourceIssueCodes.OptionShownNameConflict, field, string.Join(", ", shownConflict.Select(c => c.Resource)));
        }

        var roleIds = input.Values.SelectMany(v => v.Roles).Select(r => r.RoleId).Distinct().ToList();
        if (await db.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) != roleIds.Count)
        {
            return ResourceResult.Fail(ResourceIssueCodes.UnknownRole);
        }

        if (input.HasReplacingValue && await ReplacingConflictAsync(db, input.Id, ct) is { Count: > 0 } conflict)
        {
            return ResourceResult.Fail(ResourceIssueCodes.ReplacingOptionsConflict, ResourceFields.Values, string.Join(", ", conflict));
        }

        if (input.HasBookingRules && await BookingRulesConflictAsync(db, input.Id, ct) is { Count: > 0 } rulesConflict)
        {
            return ResourceResult.Fail(ResourceIssueCodes.OptionBookingRulesConflict, ResourceFields.Values, string.Join(", ", rulesConflict));
        }

        if (input.Id != 0 && await OffGridAsync(db, input, ct) is { Count: > 0 } offGrid)
        {
            return ResourceResult.Fail(ResourceIssueCodes.OptionSlotNotMultiple, ResourceFields.Values, string.Join(", ", offGrid));
        }

        ResourceOption entity;
        if (input.Id == 0)
        {
            entity = new ResourceOption();
            db.ResourceOptions.Add(entity);
        }
        else
        {
            var existing = await db.ResourceOptions
                .Include(o => o.Values).ThenInclude(v => v.Roles)
                .AsSplitQuery()
                .FirstOrDefaultAsync(o => o.Id == input.Id, ct);
            if (existing is null)
            {
                return ResourceResult.Fail(ResourceIssueCodes.OptionNotFound);
            }

            entity = existing;
        }

        Copy(input, entity);
        try
        {
            // Renamed values first get a temporary unique name, so swapping names does not hit the unique index
            // (EF cannot order the updates and reports a circular dependency).
            var renamed = db.ChangeTracker.Entries<ResourceOptionValue>()
                .Where(e => e.State == EntityState.Modified && e.Property(v => v.NormalizedName).IsModified)
                .Select(e => e.Entity)
                .ToList();
            var finalNames = renamed.ToDictionary(v => v, v => v.NormalizedName);
            if (renamed.Count > 0)
            {
                renamed.ForEach(v => v.NormalizedName = $"#{v.Id.ToString(CultureInfo.InvariantCulture)}");
                await db.SaveChangesAsync(ct);
                renamed.ForEach(v => v.NormalizedName = finalNames[v]);
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent delete of a role hit a constraint.
            await tx.RollbackAsync(ct);
            await using var check = await dbFactory.CreateDbContextAsync(ct);
            if (await IsDuplicateAsync(check, input, ct))
            {
                return ResourceResult.Fail(ResourceIssueCodes.NameDuplicate, ResourceFields.Name, input.Name);
            }

            if (await check.Roles.CountAsync(r => roleIds.Contains(r.Id), ct) != roleIds.Count)
            {
                return ResourceResult.Fail(ResourceIssueCodes.UnknownRole);
            }

            throw;
        }

        await RecordAsync(actor, input.Id == 0 ? EventTypes.Resources.OptionCreated : EventTypes.Resources.OptionChanged, entity);
        return new ResourceResult([], entity.Id);
    }

    /// <summary>Deletes an option with its values. Rejected with the resource names while resources use it.</summary>
    public async Task<ResourceResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await db.ResourceOptions.FirstOrDefaultAsync(o => o.Id == id, ct) is not { } option)
        {
            return ResourceResult.Fail(ResourceIssueCodes.OptionNotFound);
        }

        if (await UsedByAsync(db, id, ct) is { Count: > 0 } used)
        {
            return InUse(option, used);
        }

        db.ResourceOptions.Remove(option);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A resource started using the option between the check and the delete; the restricting foreign key fired.
            await using var check = await dbFactory.CreateDbContextAsync(ct);
            if (await UsedByAsync(check, id, ct) is not { Count: > 0 } usedNow)
            {
                throw;
            }

            return InUse(option, usedNow);
        }

        await RecordAsync(actor, EventTypes.Resources.OptionDeleted, option);
        return new ResourceResult([]);
    }

    /// <summary>Resources that use option <paramref name="optionId"/> and another option with a replacing value.</summary>
    private static Task<List<string>> ReplacingConflictAsync(ApplicationDbContext db, int optionId, CancellationToken ct) =>
        db.Resources
            .Where(r => r.Options.Any(a => a.OptionId == optionId)
                && r.Options.Any(a => a.OptionId != optionId && a.Option!.Values.Any(v => v.PriceMode == PriceMode.Replaces)))
            .OrderBy(r => r.Name)
            .Select(r => r.Name)
            .ToListAsync(ct);

    /// <summary>Resources that use option <paramref name="optionId"/> and another option with booking rules.</summary>
    private static Task<List<string>> BookingRulesConflictAsync(ApplicationDbContext db, int optionId, CancellationToken ct) =>
        db.Resources
            .Where(r => r.Options.Any(a => a.OptionId == optionId)
                && r.Options.Any(a => a.OptionId != optionId
                    && a.Option!.Values.AsQueryable().Any(ResourceOptionValue.HasBookingRulesExpression)))
            .OrderBy(r => r.Name)
            .Select(r => r.Name)
            .ToListAsync(ct);

    /// <summary>Resources using <paramref name="option"/> on which another option would be shown with the same name.</summary>
    private static async Task<List<(string Resource, ShownNameClash Clash)>> ShownNameConflictAsync(ApplicationDbContext db, ResourceOption option, CancellationToken ct)
    {
        var resources = await db.Resources.AsNoTracking()
            .Where(r => r.Options.Any(a => a.OptionId == option.Id))
            .OrderBy(r => r.Name)
            .Select(r => new
            {
                r.Name,
                Others = r.Options.Where(a => a.OptionId != option.Id)
                    .Select(a => new ResourceOption { Name = a.Option!.Name, DisplayName = a.Option.DisplayName, Translations = a.Option.Translations })
                    .ToList(),
            })
            .ToListAsync(ct);
        return resources.Select(r => (r.Name, Clash: ResourceRules.ShownNameConflict([option, .. r.Others])))
            .Where(r => r.Clash is not null).Select(r => (r.Name, r.Clash!)).ToList();
    }

    /// <summary>Resources using <paramref name="option"/> whose slot grid a value of it would leave (see <see cref="ResourceRules.ValuesOffGrid"/>).</summary>
    private static async Task<List<string>> OffGridAsync(ApplicationDbContext db, ResourceOption option, CancellationToken ct)
    {
        // Whole entities: the slot length may come from the group, which a projection does not load.
        var users = await db.Resources.AsNoTracking()
            .Where(r => r.Options.Any(a => a.OptionId == option.Id))
            .OrderBy(r => r.Name)
            .ToListAsync(ct);
        return users.Where(r => ResourceRules.ValuesOffGrid(option, r.SlotMinutes).Count > 0).Select(r => r.Name).ToList();
    }

    private static void Copy(ResourceOption from, ResourceOption to)
    {
        to.Name = from.Name;
        to.NormalizedName = from.NormalizedName;
        to.DisplayName = from.DisplayName;
        to.Description = from.Description;
        to.Translations = from.Translations;

        // Values keep their id when edited, so later bookings can reference them.
        var keep = from.Values.Where(v => v.Id != 0).Select(v => v.Id).ToHashSet();
        to.Values.RemoveAll(v => !keep.Contains(v.Id));
        foreach (var (v, position) in from.Values.Select((v, i) => (v, i)))
        {
            var target = v.Id == 0 ? null : to.Values.FirstOrDefault(x => x.Id == v.Id);
            if (target is null)
            {
                target = new ResourceOptionValue();
                to.Values.Add(target);
            }

            target.Name = v.Name;
            target.Translations = v.Translations;
            target.NormalizedName = v.NormalizedName;
            target.Position = position;
            target.Price = v.Price;
            target.PriceUnit = v.PriceUnit;
            target.PriceMode = v.PriceMode;
            target.UsableByAll = v.UsableByAll;
            target.SlotMinutes = v.SlotMinutes;
            target.MinDurationMinutes = v.MinDurationMinutes;
            target.EndRule = v.EndRule;

            // Sync instead of replace: a removed and re-added row with the same key would conflict in the change tracker.
            target.Roles.RemoveAll(x => v.Roles.All(r => r.RoleId != x.RoleId));
            target.Roles.AddRange(v.Roles
                .Where(r => target.Roles.All(x => x.RoleId != r.RoleId))
                .Select(r => new ResourceOptionValueRole { RoleId = r.RoleId })
                .ToList());
        }
    }

    private static ResourceResult InUse(ResourceOption option, List<string> resources) =>
        ResourceResult.Fail(ResourceIssueCodes.OptionInUse, ResourceFields.General, option.Name, string.Join(", ", resources));

    private static Task<List<string>> UsedByAsync(ApplicationDbContext db, int optionId, CancellationToken ct) =>
        db.Resources.Where(r => r.Options.Any(a => a.OptionId == optionId)).OrderBy(r => r.Name).Select(r => r.Name).ToListAsync(ct);

    private static Task<bool> IsDuplicateAsync(ApplicationDbContext db, ResourceOption input, CancellationToken ct) =>
        db.ResourceOptions.AnyAsync(o => o.NormalizedName == input.NormalizedName && o.Id != input.Id, ct);

    private Task RecordAsync(ClaimsPrincipal actor, string type, ResourceOption option) => events.RecordAsync(OptionEvent(actor, type, option));

    /// <summary>Event of type <paramref name="type"/> with the saved <paramref name="option"/> as subject.</summary>
    internal static EventRecord OptionEvent(ClaimsPrincipal actor, string type, ResourceOption option) =>
        new(EventLevel.Information, EventCategory.Resources, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.ResourceOption, option.Id.ToString(CultureInfo.InvariantCulture), option.Name));
}
