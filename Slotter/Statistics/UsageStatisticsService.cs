using Slotter.Localization;
using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Payments;
using Slotter.Users;

namespace Slotter.Statistics;

public enum StatisticsProblem
{
    NotPermitted,

    /// <summary>The from date is after the to date.</summary>
    InvalidPeriod,

    /// <summary>The period is longer than <see cref="UsageStatisticsService.MaxDays"/> days.</summary>
    PeriodTooLong,

}

public sealed record StatisticsResult(UsageStatistics? Value, StatisticsProblem? Problem = null)
{
    public bool Succeeded => Problem is null;
}

/// <summary>A counted booking with the columns of the export.</summary>
public sealed record StatisticsExportRow(
    StatisticsBooking Booking,
    string ResourceName,
    string? GroupName,
    PaymentStatus PaymentStatus);

public sealed record StatisticsExport(DateOnly From, DateOnly To, IReadOnlyList<StatisticsDimension> Dimensions, IReadOnlyList<StatisticsExportRow> Rows);

public sealed record StatisticsExportResult(StatisticsExport? Value, StatisticsProblem? Problem = null)
{
    public bool Succeeded => Problem is null;
}

/// <summary>
/// Usage statistics of resources (see spec usage-statistics). Counts bookings that are not cancelled and start in the period; reads
/// only. Requires <see cref="Permissions.ViewStatistics"/>.
/// </summary>
public sealed class UsageStatisticsService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IOptionsMonitor<BookingsOptions> bookingOptions,
    IOptions<UserAttributeOptions> userAttributes,
    Microsoft.Extensions.Localization.IStringLocalizer<Slotter.Resources.AppStrings> localizer)
{
    /// <summary>Longest period in days (10 years).</summary>
    public const int MaxDays = 3653;

    /// <summary>Periods must end before this year.</summary>
    private const int LastYear = 9999;

    public async Task<StatisticsResult> GetAsync(ClaimsPrincipal actor, StatisticsQuery query, CultureInfo culture, CancellationToken ct = default)
    {
        var (problem, data) = await LoadAsync(actor, query, culture, ct);
        if (problem is not null)
        {
            return new StatisticsResult(null, problem);
        }

        return new StatisticsResult(UsageStatisticsCalculator.Calculate(data!.From, data.To, data.Resources, data.Bookings, data.Dimensions,
            KnownFilters(query.Filters, data.Dimensions), StringComparer.Create(culture, ignoreCase: true)));
    }

    /// <summary>Filters on dimensions of the scope; filters on dimensions that no longer exist are ignored.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string?>>? KnownFilters(
        IReadOnlyDictionary<string, IReadOnlyList<string?>>? filters, IReadOnlyList<StatisticsDimension> dimensions) =>
        filters?.Where(f => dimensions.Any(d => d.Key == f.Key)).ToDictionary(f => f.Key, f => f.Value);

    /// <summary>Counted bookings of the scope that pass the filters, ordered by start, with the payment status.</summary>
    public async Task<StatisticsExportResult> ExportAsync(ClaimsPrincipal actor, StatisticsQuery query, CultureInfo culture, CancellationToken ct = default)
    {
        var (problem, data) = await LoadAsync(actor, query, culture, ct);
        if (problem is not null)
        {
            return new StatisticsExportResult(null, problem);
        }

        var bookings = data!.Bookings.Where(b => UsageStatisticsCalculator.Matches(b, KnownFilters(query.Filters, data.Dimensions))).OrderBy(b => b.Start).ThenBy(b => b.Id).ToList();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var payments = await PaymentQueries.LatestOfBookingsAsync(db, bookings.Select(b => b.Id).ToList(), ct);
        var resources = data.Resources.ToDictionary(r => r.Id);
        var rows = bookings.Select(b => new StatisticsExportRow(b, resources[b.ResourceId].Name, resources[b.ResourceId].GroupName,
            payments.GetValueOrDefault(b.Id)?.Status ?? PaymentStatus.NotPaid)).ToList();
        return new StatisticsExportResult(new StatisticsExport(data.From, data.To, data.Dimensions, rows));
    }

    /// <summary>Resource groups and resources that can be selected as scope, sorted by name.</summary>
    public async Task<(List<(int Id, string Name)> Groups, List<StatisticsResource> Resources)> ScopesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var groups = (await db.ResourceGroups.AsNoTracking().Select(g => new { g.Id, g.Name, g.Translations }).ToListAsync(ct))
            .Select(g => (g.Id, Name: Localized.LocalName(g.Name, g.Translations))).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        var resources = (await ResourcesAsync(db.Resources.AsNoTracking(), CultureInfo.CurrentUICulture, ct))
            .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return (groups, resources);
    }

    private sealed record Data(
        DateOnly From,
        DateOnly To,
        List<StatisticsResource> Resources,
        List<StatisticsBooking> Bookings,
        List<StatisticsDimension> Dimensions);

    private async Task<(StatisticsProblem?, Data?)> LoadAsync(ClaimsPrincipal actor, StatisticsQuery query, CultureInfo culture, CancellationToken ct)
    {
        if (actor.UserId() is not { Length: > 0 } userId || !await permissions.HasPermissionAsync(userId, Permissions.ViewStatistics, ct))
        {
            return (StatisticsProblem.NotPermitted, null);
        }

        var (from, to) = UsageStatisticsCalculator.Period(query.From, query.To, DateOnly.FromDateTime(clock.Now));
        // Dates near the end of the calendar are rejected, so interval and period ends stay representable.
        if (from > to || to.Year >= LastYear)
        {
            return (StatisticsProblem.InvalidPeriod, null);
        }

        if (to.DayNumber - from.DayNumber + 1 > MaxDays)
        {
            return (StatisticsProblem.PeriodTooLong, null);
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var scope = query.Scope ?? StatisticsScope.All;
        var resourceQuery = db.Resources.AsNoTracking();
        if (scope.ResourceId is { } resourceId)
        {
            resourceQuery = resourceQuery.Where(r => r.Id == resourceId);
        }
        else if (scope.GroupId is { } groupId)
        {
            resourceQuery = resourceQuery.Where(r => r.GroupId == groupId);
        }

        var resources = await ResourcesAsync(resourceQuery, culture, ct);
        var resourceIds = resources.Select(r => r.Id).ToList();
        var groupIds = resources.Where(r => r.GroupId != null).Select(r => r.GroupId!.Value).Distinct().ToList();
        var groupOf = resources.ToDictionary(r => r.Id, r => r.GroupId);

        // Dimensions
        var assignments = await db.ResourceOptionAssignments.AsNoTracking().Where(a => resourceIds.Contains(a.ResourceId))
            .Select(a => new { a.ResourceId, a.OptionId, a.Option!.Name, a.Option.Translations }).ToListAsync(ct);
        var options = assignments.GroupBy(a => a.OptionId)
            .Select(g => (Id: g.Key, g.First().Name, Label: Localized.Name(g.First().Name, g.First().Translations, culture.TwoLetterISOLanguageName)))
            .OrderBy(o => o.Label, StringComparer.Create(culture, true)).ToList();
        var optionIds = options.Select(o => o.Id).ToList();
        var optionOfValue = await db.ResourceOptionValues.AsNoTracking().Where(v => optionIds.Contains(v.OptionId))
            .ToDictionaryAsync(v => v.Id, v => v.OptionId, ct);
        var assigned = assignments.Select(a => (a.ResourceId, a.OptionId)).ToHashSet();

        var attributes = bookingOptions.CurrentValue.Attributes
            .Where(a => a.Type is BookingAttributeType.Select or BookingAttributeType.Checkbox).ToList();

        var fieldAssignments = await db.BookingFieldAssignments.AsNoTracking()
            .Where(a => (a.Field!.Type == BookingAttributeType.Select || a.Field.Type == BookingAttributeType.Checkbox)
                        && ((a.ResourceId != null && resourceIds.Contains(a.ResourceId.Value))
                            || (a.ResourceGroupId != null && groupIds.Contains(a.ResourceGroupId.Value))))
            .Select(a => new
            {
                a.FieldId, a.Field!.Label, a.Field.Type, a.ResourceId, a.ResourceGroupId,
                Owner = a.ResourceId != null ? db.Resources.Where(r => r.Id == a.ResourceId).Select(r => r.Name).First()
                    : db.ResourceGroups.Where(g => g.Id == a.ResourceGroupId).Select(g => g.Name).First(),
                OwnerTranslations = a.ResourceId != null ? db.Resources.Where(r => r.Id == a.ResourceId).Select(r => r.Translations).First()
                    : db.ResourceGroups.Where(g => g.Id == a.ResourceGroupId).Select(g => g.Translations).First(),
            })
            .ToListAsync(ct);
        var comparer = StringComparer.Create(culture, true);
        var fields = fieldAssignments.GroupBy(a => a.FieldId)
            .Select(g => new
            {
                Id = g.Key, g.First().Label, g.First().Type,
                ResourceIds = g.Where(a => a.ResourceId != null).Select(a => a.ResourceId!.Value).ToHashSet(),
                GroupIds = g.Where(a => a.ResourceGroupId != null).Select(a => a.ResourceGroupId!.Value).ToHashSet(),
                Owners = g.Select(a => Localized.Name(a.Owner, a.OwnerTranslations, culture.TwoLetterISOLanguageName)).Distinct().Order(comparer).ToList(),
            })
            .ToList();
        // A shared field is one dimension; fields with the same label are told apart by the groups and resources using them.
        var sameLabel = fields.GroupBy(f => f.Label, comparer).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(comparer);
        var fieldLabels = fields.ToDictionary(f => f.Id, f => sameLabel.Contains(f.Label) ? $"{f.Label} ({string.Join(", ", f.Owners)})" : f.Label);
        // Same label and the same owners: the type tells them apart, the id if that is the same too.
        using var language = Slotter.Localization.CultureScope.Use(culture);
        foreach (var group in fields.GroupBy(f => fieldLabels[f.Id], comparer).Where(g => g.Count() > 1).ToList())
        {
            foreach (var f in group)
            {
                var type = localizer[$"Event_QuestionType_{f.Type}"].Value;
                fieldLabels[f.Id] = group.Count(o => o.Type == f.Type) > 1
                    ? $"{fieldLabels[f.Id]} ({type}, {f.Id.ToString(CultureInfo.InvariantCulture)})"
                    : $"{fieldLabels[f.Id]} ({type})";
            }
        }

        fields = fields.OrderBy(f => fieldLabels[f.Id], comparer).ToList();

        var userDefinitions = userAttributes.Value.Attributes.Where(a => a.Statistics).ToList();

        var dimensions = new List<StatisticsDimension>();
        dimensions.AddRange(options.Select(o => new StatisticsDimension(StatisticsDimension.KeyOf(DimensionKind.Option,
            o.Id.ToString(CultureInfo.InvariantCulture)), DimensionKind.Option, o.Label)));
        dimensions.AddRange(attributes.Select(a => new StatisticsDimension(StatisticsDimension.KeyOf(DimensionKind.Attribute, a.Key),
            DimensionKind.Attribute, a.LabelFor(culture), a.Type == BookingAttributeType.Checkbox)));
        dimensions.AddRange(fields.Select(f => new StatisticsDimension(StatisticsDimension.KeyOf(DimensionKind.Field,
            f.Id.ToString(CultureInfo.InvariantCulture)), DimensionKind.Field, fieldLabels[f.Id], f.Type == BookingAttributeType.Checkbox)));
        dimensions.AddRange(userDefinitions.Select(d => new StatisticsDimension(StatisticsDimension.KeyOf(DimensionKind.User, d.Key),
            DimensionKind.User, d.LabelFor(culture))));

        // Bookings
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var rows = await db.Bookings.AsNoTracking()
            .AsSplitQuery()
            .Where(b => b.CancelledAt == null && b.Start >= start && b.Start < end && resourceIds.Contains(b.ResourceId))
            .Select(b => new
            {
                b.Id, b.ResourceId, b.Start, b.End, b.PricePerHour, b.PricePerDay, b.UserId,
                Values = b.Values.Select(v => new { v.ValueId, v.OptionName, v.ValueName, v.ValueNameTranslations }).ToList(),
                Attributes = b.Attributes.Select(a => new { a.Key, a.Value, a.ValueLabel }).ToList(),
                Fields = b.FieldValues.Where(f => f.FieldId != null).Select(f => new { f.FieldId, f.Value, f.GivenBy }).ToList(),
            })
            .ToListAsync(ct);

        var userIds = rows.Where(r => r.UserId != null).Select(r => r.UserId!).Distinct().ToList();
        var userKeys = userDefinitions.Select(d => d.Key).ToList();
        var userValues = (await db.UserAttributeValues.AsNoTracking()
                .Where(v => userIds.Contains(v.UserId) && userKeys.Contains(v.Key)).ToListAsync(ct))
            .ToLookup(v => v.UserId);

        var bookings = rows.Select(r =>
        {
            var values = new Dictionary<string, BookingDimensionValue>();
            foreach (var option in options)
            {
                var value = r.Values.FirstOrDefault(v => v.ValueId is { } id ? optionOfValue.GetValueOrDefault(id) == option.Id
                    : string.Equals(v.OptionName, option.Name, StringComparison.OrdinalIgnoreCase));
                if (value is not null || assigned.Contains((r.ResourceId, option.Id)))
                {
                    values[StatisticsDimension.KeyOf(DimensionKind.Option, option.Id.ToString(CultureInfo.InvariantCulture))] =
                        new BookingDimensionValue(value?.ValueName, value is null ? null
                            : Localized.Pick(value.ValueName, value.ValueNameTranslations, culture.TwoLetterISOLanguageName));
                }
            }

            foreach (var attribute in attributes)
            {
                var answer = r.Attributes.FirstOrDefault(a => a.Key == attribute.Key);
                var stored = answer?.Value;
                // Label of the current choice, else the label stored with the booking (choice removed since).
                var label = attribute.Type == BookingAttributeType.Select && stored is not null
                    ? attribute.Choices.FirstOrDefault(c => c.Value == stored)?.LabelFor(culture) ?? answer!.ValueLabel ?? stored
                    : stored;
                values[StatisticsDimension.KeyOf(DimensionKind.Attribute, attribute.Key)] = new BookingDimensionValue(stored, label);
            }

            foreach (var field in fields)
            {
                var answers = r.Fields.Where(f => f.FieldId == field.Id).ToList();
                var applies = answers.Count > 0 || field.ResourceIds.Contains(r.ResourceId)
                              || (groupOf.GetValueOrDefault(r.ResourceId) is { } g && field.GroupIds.Contains(g));
                if (applies)
                {
                    // A field answered by both sides counts with the staff answer.
                    var answer = answers.OrderByDescending(a => a.GivenBy).FirstOrDefault()?.Value;
                    values[StatisticsDimension.KeyOf(DimensionKind.Field, field.Id.ToString(CultureInfo.InvariantCulture))] =
                        new BookingDimensionValue(answer, answer);
                }
            }

            var own = r.UserId is null ? [] : userValues[r.UserId].ToList();
            foreach (var definition in userDefinitions)
            {
                var value = own.FirstOrDefault(v => v.Key == definition.Key)?.Value;
                values[StatisticsDimension.KeyOf(DimensionKind.User, definition.Key)] = new BookingDimensionValue(value, value?.Trim());
            }

            return new StatisticsBooking(r.Id, r.ResourceId, r.Start, r.End, BookingPrice.For(r.PricePerHour, r.PricePerDay, r.Start, r.End), values);
        }).ToList();

        return (null, new Data(from, to, resources, bookings, dimensions));
    }

    /// <summary>Resources of <paramref name="query"/> with names of resource and group in <paramref name="culture"/>.</summary>
    private static async Task<List<StatisticsResource>> ResourcesAsync(IQueryable<Bookables.Resource> query, CultureInfo culture, CancellationToken ct)
    {
        var language = culture.TwoLetterISOLanguageName;
        var rows = await query.Select(r => new
        {
            r.Id, r.Name, r.Translations, r.GroupId, GroupName = r.Group == null ? null : r.Group.Name,
            GroupTranslations = r.Group == null ? null : r.Group.Translations,
        }).ToListAsync(ct);
        return rows.Select(r => new StatisticsResource(r.Id, Localized.Name(r.Name, r.Translations, language), r.GroupId,
            r.GroupName is null ? null : Localized.Name(r.GroupName, r.GroupTranslations ?? [], language))).ToList();
    }
}
