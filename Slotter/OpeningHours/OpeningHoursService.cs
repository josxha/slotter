using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Data;

namespace Slotter.OpeningHours;

public sealed class SaveResult
{
    public int? Id { get; init; }
    public List<Message> Errors { get; init; } = [];
    public List<Message> Warnings { get; init; } = [];
    public bool Succeeded => Id is not null && Errors.Count == 0;
}

public sealed class DeleteResult
{
    public bool Deleted { get; init; }

    /// <summary>Names of schedules limited by the schedule that blocked the deletion.</summary>
    public List<string> UsedBySchedules { get; init; } = [];
}

/// <summary>Reads and changes schedules. All changes require the permission <see cref="Policies.ManageOpeningHours"/>.</summary>
public sealed class OpeningHoursService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    AuthenticationStateProvider authenticationStateProvider,
    IAuthorizationService authorizationService)
{
    public async Task<bool> CanManageAsync()
    {
        var state = await authenticationStateProvider.GetAuthenticationStateAsync();
        var result = await authorizationService.AuthorizeAsync(state.User, Policies.ManageOpeningHours);
        return result.Succeeded;
    }

    public async Task<List<Schedule>> ListAsync()
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var all = await LoadAllAsync(db);
        return all.Values.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public async Task<Schedule?> GetAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var all = await LoadAllAsync(db);
        return all.GetValueOrDefault(id);
    }

    /// <summary>Effective hours of the seven days starting on <paramref name="monday"/>.</summary>
    public async Task<IReadOnlyList<DayHours>?> GetWeekAsync(int id, DateOnly monday)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var all = await LoadAllAsync(db);
        return all.ContainsKey(id) ? new OpeningHoursCalculator(all).GetRange(id, monday, 7) : null;
    }

    public async Task<SaveResult> SaveAsync(ScheduleInput input)
    {
        await EnsureCanManageAsync();

        await using var db = await dbFactory.CreateDbContextAsync();
        var all = await LoadAllAsync(db);

        var validation = ScheduleValidator.Validate(input, all);
        if (!validation.IsValid)
        {
            return new SaveResult { Errors = validation.Errors };
        }

        Schedule schedule;
        if (input.Id is { } id)
        {
            schedule = await db.Schedules
                .Include(s => s.SeasonalPeriods)
                .Include(s => s.Overrides)
                .SingleOrDefaultAsync(s => s.Id == id)
                ?? throw new KeyNotFoundException($"Schedule {id} not found.");

            // Compare against the version the editor started from (FR-020).
            db.Entry(schedule).Property(s => s.Version).OriginalValue = input.Version;
        }
        else
        {
            schedule = new Schedule();
            db.Schedules.Add(schedule);
        }

        ScheduleValidator.Apply(input, schedule);
        schedule.Version = input.Version + 1;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new SaveResult { Errors = [new Message("OpeningHours_Error_Conflict")] };
        }
        catch (DbUpdateException)
        {
            // Unique index violation: another user created the same name in the meantime.
            if (await NameExistsAsync(input))
            {
                return new SaveResult { Errors = [new Message("OpeningHours_Error_NameInUse", input.Name.Trim())] };
            }

            throw;
        }

        return new SaveResult { Id = schedule.Id, Warnings = validation.Warnings };
    }

    public async Task<DeleteResult> DeleteAsync(int id)
    {
        await EnsureCanManageAsync();

        await using var db = await dbFactory.CreateDbContextAsync();
        var children = await db.Schedules.Where(s => s.ParentId == id).Select(s => s.Name).ToListAsync();
        if (children.Count > 0)
        {
            return new DeleteResult { UsedBySchedules = children };
        }

        var deleted = await db.Schedules.Where(s => s.Id == id).ExecuteDeleteAsync();
        return new DeleteResult { Deleted = deleted > 0 };
    }

    private async Task EnsureCanManageAsync()
    {
        if (!await CanManageAsync())
        {
            throw new UnauthorizedAccessException("Permission 'Manage opening hours' required.");
        }
    }

    private async Task<bool> NameExistsAsync(ScheduleInput input)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var name = input.Name.Trim();
        return await db.Schedules.AnyAsync(s => s.Id != input.Id && s.Name == name);
    }

    private static async Task<Dictionary<int, Schedule>> LoadAllAsync(ApplicationDbContext db) =>
        await db.Schedules
            .AsNoTracking()
            .Include(s => s.SeasonalPeriods)
            .Include(s => s.Overrides)
            .AsSplitQuery()
            .ToDictionaryAsync(s => s.Id);
}
