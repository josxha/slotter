using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;
using Slotter.EventLog;

namespace Slotter.OpeningHours;

/// <summary>Outcome of a save or delete. <see cref="Errors"/> empty = success.</summary>
public sealed record OpeningHoursResult(IReadOnlyList<ScheduleIssue> Errors, IReadOnlyList<ScheduleIssue> Hints, int? Id = null)
{
    public bool Succeeded => Errors.Count == 0;
}

public static class DeleteIssueCodes
{
    public const string ScheduleInUse = "ScheduleInUse";
    public const string ScheduleNotFound = "ScheduleNotFound";
    public const string ScheduleUsedByResource = "ScheduleUsedByResource";
}

/// <summary>Loads, validates, saves and deletes opening hours schedules. Changes are recorded in the event log.</summary>
public sealed class OpeningHoursService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IOptions<OpeningHoursOptions> options,
    IEventRecorder events,
    Slotter.Bookings.LocalClock clock)
{
    /// <summary>All schedules with windows, exceptions and parent navigations, sorted by name.</summary>
    public async Task<List<OpeningHoursSchedule>> GetAllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await LoadAllAsync(db, ct);
    }

    /// <summary>
    /// One schedule with windows, exceptions and its parent chain (each parent with windows and exceptions), or null.
    /// Loads only the schedules of the chain.
    /// </summary>
    public async Task<OpeningHoursSchedule?> GetAsync(int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var schedule = await LoadOneAsync(db, id, ct);
        var visited = new HashSet<int> { id };
        for (var current = schedule; current?.ParentScheduleId is { } parentId && visited.Add(parentId); current = current.ParentSchedule)
        {
            current.ParentSchedule = await LoadOneAsync(db, parentId, ct);
        }

        return schedule;
    }

    /// <summary>
    /// True if [<paramref name="start"/>, <paramref name="end"/>) (local time of the installation time zone)
    /// lies within the effective opening hours of the schedule. False if the schedule does not exist.
    /// </summary>
    public async Task<bool> IsWithinOpeningHoursAsync(int scheduleId, DateTime start, DateTime end, CancellationToken ct = default)
    {
        var schedule = await GetAsync(scheduleId, ct);
        return schedule is not null && OpeningHoursCalculator.IsWithinOpeningHours(schedule, start, end);
    }

    /// <summary>Today's date in the installation time zone.</summary>
    public DateOnly Today() => DateOnly.FromDateTime(clock.Now);

    /// <summary>Effective opening hours of the 7 days starting at <paramref name="weekStart"/>.</summary>
    public async Task<List<DayOpeningHours>> GetWeekAsync(int id, DateOnly weekStart, CancellationToken ct = default)
    {
        var schedule = await GetAsync(id, ct) ?? throw new KeyNotFoundException($"Schedule {id} not found.");
        return Enumerable.Range(0, 7).Select(i => OpeningHoursCalculator.GetDay(schedule, weekStart.AddDays(i))).ToList();
    }

    /// <summary>
    /// Creates (<c>Id == 0</c>) or updates a schedule. Windows and exceptions of the input replace the stored ones.
    /// The input is not tracked; navigation <see cref="OpeningHoursSchedule.ParentSchedule"/> is ignored.
    /// </summary>
    public async Task<OpeningHoursResult> SaveAsync(ClaimsPrincipal actor, OpeningHoursSchedule input, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var others = await db.OpeningHoursSchedules.AsNoTracking()
            .Include(s => s.WeeklyWindows)
            .Where(s => s.Id != input.Id)
            .ToListAsync(ct);

        var validation = ScheduleValidator.Validate(input, others);
        if (!validation.IsValid)
        {
            return new OpeningHoursResult(validation.Errors, validation.Hints);
        }

        OpeningHoursSchedule entity;
        if (input.Id == 0)
        {
            entity = new OpeningHoursSchedule();
            db.OpeningHoursSchedules.Add(entity);
        }
        else
        {
            var existing = await db.OpeningHoursSchedules
                .Include(s => s.WeeklyWindows)
                .Include(s => s.Exceptions).ThenInclude(x => x.Windows)
                .FirstOrDefaultAsync(s => s.Id == input.Id, ct);
            if (existing is null)
            {
                return new OpeningHoursResult([new ScheduleIssue(DeleteIssueCodes.ScheduleNotFound, "")], []);
            }

            entity = existing;
            db.RemoveRange(entity.Exceptions.SelectMany(x => x.Windows));
            db.RemoveRange(entity.Exceptions);
            db.RemoveRange(entity.WeeklyWindows);
            entity.Exceptions.Clear();
            entity.WeeklyWindows.Clear();
        }

        entity.Name = input.Name.Trim();
        entity.NormalizedName = OpeningHoursSchedule.Normalize(input.Name);
        entity.ValidFrom = input.ValidFrom;
        entity.ValidUntil = input.ValidUntil;
        entity.ParentScheduleId = input.ParentScheduleId;
        entity.Color = input.Color;
        entity.WeeklyWindows.AddRange(input.WeeklyWindows
            .OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartMinute)
            .Select(w => new WeeklyTimeWindow { DayOfWeek = w.DayOfWeek, StartMinute = w.StartMinute, EndMinute = w.EndMinute }));
        entity.Exceptions.AddRange(input.Exceptions
            .OrderBy(x => x.StartDate)
            .Select(x => new OpeningHoursException
            {
                StartDate = x.StartDate,
                EndDate = x.EndDate,
                Reason = x.Reason.Trim(),
                IsClosed = x.IsClosed,
                Windows = x.IsClosed
                    ? []
                    : x.Windows.OrderBy(w => w.StartMinute)
                        .Select(w => new ExceptionTimeWindow { StartMinute = w.StartMinute, EndMinute = w.EndMinute })
                        .ToList(),
            }));

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            if (!await NameTakenAsync(db, entity, ct))
            {
                throw;
            }

            // Concurrent insert of the same name hit the unique index.
            return new OpeningHoursResult([new ScheduleIssue(ScheduleIssueCodes.NameDuplicate, ScheduleFields.Name, entity.Name)], []);
        }

        await RecordAsync(actor, input.Id == 0 ? EventTypes.OpeningHours.ScheduleCreated : EventTypes.OpeningHours.ScheduleChanged, entity);
        return new OpeningHoursResult([], validation.Hints, entity.Id);
    }

    /// <summary>Deletes a schedule with windows and exceptions unless another schedule uses it as parent or a resource uses it.</summary>
    public async Task<OpeningHoursResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var schedule = await db.OpeningHoursSchedules.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (schedule is null)
        {
            return new OpeningHoursResult([new ScheduleIssue(DeleteIssueCodes.ScheduleNotFound, "")], []);
        }

        var dependents = await db.OpeningHoursSchedules
            .Where(s => s.ParentScheduleId == id)
            .OrderBy(s => s.Name)
            .Select(s => s.Name)
            .ToListAsync(ct);
        if (dependents.Count > 0)
        {
            return new OpeningHoursResult([new ScheduleIssue(DeleteIssueCodes.ScheduleInUse, "", schedule.Name, string.Join(", ", dependents))], []);
        }

        var resources = await ResourcesUsingAsync(db, id, ct);
        if (resources.Count > 0)
        {
            return new OpeningHoursResult([new ScheduleIssue(DeleteIssueCodes.ScheduleUsedByResource, "", schedule.Name, string.Join(", ", resources))], []);
        }

        db.OpeningHoursSchedules.Remove(schedule);
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A parent assignment committed between the check and the delete hits the restricting foreign key.
            db.ChangeTracker.Clear();
            var names = await db.OpeningHoursSchedules.Where(s => s.ParentScheduleId == id).OrderBy(s => s.Name).Select(s => s.Name).ToListAsync(ct);
            if (names.Count > 0)
            {
                return new OpeningHoursResult([new ScheduleIssue(DeleteIssueCodes.ScheduleInUse, "", schedule.Name, string.Join(", ", names))], []);
            }

            var usingResources = await ResourcesUsingAsync(db, id, ct);
            if (usingResources.Count > 0)
            {
                return new OpeningHoursResult([new ScheduleIssue(DeleteIssueCodes.ScheduleUsedByResource, "", schedule.Name, string.Join(", ", usingResources))], []);
            }

            throw;
        }

        await RecordAsync(actor, EventTypes.OpeningHours.ScheduleDeleted, schedule);
        return new OpeningHoursResult([], []);
    }

    private Task RecordAsync(ClaimsPrincipal actor, string type, OpeningHoursSchedule schedule) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.OpeningHours, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.OpeningHoursSchedule, schedule.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), schedule.Name)));

    /// <summary>Names of resource groups, then resources, that use the schedule as default or role schedule.</summary>
    private static async Task<List<string>> ResourcesUsingAsync(ApplicationDbContext db, int scheduleId, CancellationToken ct)
    {
        var groups = await db.ResourceGroups
            .Where(g => g.DefaultScheduleId == scheduleId || g.RoleSchedules.Any(rs => rs.ScheduleId == scheduleId))
            .OrderBy(g => g.Name)
            .Select(g => g.Name)
            .ToListAsync(ct);
        var resources = await db.Resources
            .Where(r => r.OwnDefaultScheduleId == scheduleId || r.OwnRoleSchedules.Any(rs => rs.ScheduleId == scheduleId))
            .OrderBy(r => r.Name)
            .Select(r => r.Name)
            .ToListAsync(ct);
        return [.. groups, .. resources];
    }

    private static async Task<OpeningHoursSchedule?> LoadOneAsync(ApplicationDbContext db, int id, CancellationToken ct)
    {
        var schedule = await db.OpeningHoursSchedules.AsNoTracking()
            .Include(s => s.WeeklyWindows)
            .Include(s => s.Exceptions).ThenInclude(x => x.Windows)
            .AsSplitQuery()
            .FirstOrDefaultAsync(s => s.Id == id, ct);
        if (schedule is not null)
        {
            Sort(schedule);
        }

        return schedule;
    }

    private static void Sort(OpeningHoursSchedule s)
    {
        s.WeeklyWindows = s.WeeklyWindows.OrderBy(w => w.DayOfWeek).ThenBy(w => w.StartMinute).ToList();
        s.Exceptions = s.Exceptions.OrderBy(x => x.StartDate).ToList();
        foreach (var x in s.Exceptions)
        {
            x.Windows = x.Windows.OrderBy(w => w.StartMinute).ToList();
        }
    }

    private static async Task<List<OpeningHoursSchedule>> LoadAllAsync(ApplicationDbContext db, CancellationToken ct)
    {
        // Loading all schedules in one context fixes up every ParentSchedule navigation.
        var all = await db.OpeningHoursSchedules.AsNoTrackingWithIdentityResolution()
            .Include(s => s.WeeklyWindows)
            .Include(s => s.Exceptions).ThenInclude(x => x.Windows)
            .AsSplitQuery()
            .ToListAsync(ct);
        var byId = all.ToDictionary(s => s.Id);
        foreach (var s in all)
        {
            s.ParentSchedule = s.ParentScheduleId is { } pid && byId.TryGetValue(pid, out var p) ? p : null;
            Sort(s);
        }

        return all.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static async Task<bool> NameTakenAsync(ApplicationDbContext db, OpeningHoursSchedule entity, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return await db.OpeningHoursSchedules.AnyAsync(s => s.NormalizedName == entity.NormalizedName && s.Id != entity.Id, ct);
    }
}
