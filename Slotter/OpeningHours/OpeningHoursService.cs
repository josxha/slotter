using Slotter.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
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

public enum DeleteStatus
{
    Deleted,
    NotFound,
    InUse,
    AccessDenied
}

public sealed class DeleteResult
{
    public DeleteStatus Status { get; init; }

    /// <summary>Names of schedules limited by the schedule when <see cref="Status"/> is <see cref="DeleteStatus.InUse"/>.</summary>
    public List<string> UsedBySchedules { get; init; } = [];
}

/// <summary>Changes schedules. Every command requires the permission <see cref="Permissions.ManageOpeningHours"/> (FR-019);
/// without it, commands return an access-denied result.</summary>
public sealed class OpeningHoursService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    IAuthorizationService authorizationService)
{
    public async Task<bool> CanManageAsync(ClaimsPrincipal user) =>
        (await authorizationService.AuthorizeAsync(user, Permissions.ManageOpeningHours)).Succeeded;

    public async Task<SaveResult> SaveAsync(ClaimsPrincipal user, ScheduleInput input)
    {
        if (!await CanManageAsync(user))
        {
            // Permission may have been removed while the editor was open (spec 002, Story 2).
            return new SaveResult { Errors = [new Message("OpeningHours_Error_AccessDenied")] };
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        // All schedules: needed for name uniqueness and the parent chain; saves are rare.
        var all = await OpeningHoursQueries.Full(db).ToDictionaryAsync(s => s.Id);

        if (input.Id is { } existingId && !all.ContainsKey(existingId))
        {
            return new SaveResult { Errors = [new Message("OpeningHours_Error_Deleted")] };
        }

        var validation = ScheduleValidator.Validate(input, all);
        if (!validation.IsValid)
        {
            return new SaveResult { Errors = validation.Errors };
        }

        Schedule schedule;
        if (input.Id is { } id)
        {
            var found = await db.Schedules
                .Include(s => s.SeasonalPeriods)
                .Include(s => s.Overrides)
                .SingleOrDefaultAsync(s => s.Id == id);
            if (found is null)
            {
                return new SaveResult { Errors = [new Message("OpeningHours_Error_Deleted")] };
            }

            schedule = found;
            // Compare against the version the editor started from (FR-020).
            db.Entry(schedule).Property(s => s.Version).OriginalValue = input.Version;
        }
        else
        {
            schedule = new Schedule();
            db.Schedules.Add(schedule);
        }

        input.ApplyTo(schedule);
        schedule.Version = input.Version + 1;

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Changed or deleted by someone else since the editor loaded it.
            return new SaveResult { Errors = [new Message("OpeningHours_Error_Conflict")] };
        }
        catch (DbUpdateException)
        {
            // Unique index or foreign key: another user changed data in the meantime.
            if (await NameExistsAsync(input))
            {
                return new SaveResult { Errors = [new Message("OpeningHours_Error_NameInUse", input.Name.Trim())] };
            }

            if (input.ParentId is { } parentId && !await ExistsAsync(parentId))
            {
                return new SaveResult { Errors = [new Message("OpeningHours_Error_ParentNotFound")] };
            }

            throw;
        }

        return new SaveResult { Id = schedule.Id, Warnings = validation.Warnings };
    }

    public async Task<DeleteResult> DeleteAsync(ClaimsPrincipal user, int id)
    {
        if (!await CanManageAsync(user))
        {
            return new DeleteResult { Status = DeleteStatus.AccessDenied };
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var children = await ChildrenAsync(db, id);
        if (children.Count > 0)
        {
            return new DeleteResult { Status = DeleteStatus.InUse, UsedBySchedules = children };
        }

        try
        {
            var deleted = await db.Schedules.Where(s => s.Id == id).ExecuteDeleteAsync();
            return new DeleteResult { Status = deleted > 0 ? DeleteStatus.Deleted : DeleteStatus.NotFound };
        }
        catch (SqliteException e) when (e.SqliteErrorCode == 19) // SQLITE_CONSTRAINT: a child was added meanwhile
        {
            return new DeleteResult { Status = DeleteStatus.InUse, UsedBySchedules = await ChildrenAsync(db, id) };
        }
    }

    private static Task<List<string>> ChildrenAsync(ApplicationDbContext db, int id) =>
        db.Schedules.Where(s => s.ParentId == id).Select(s => s.Name).ToListAsync();

    private async Task<bool> NameExistsAsync(ScheduleInput input)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var normalized = Schedule.Normalize(input.Name);
        return await db.Schedules.AnyAsync(s => s.Id != input.Id && s.NormalizedName == normalized);
    }

    private async Task<bool> ExistsAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Schedules.AnyAsync(s => s.Id == id);
    }
}
