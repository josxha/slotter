using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;

namespace Slotter.Projects;

/// <summary>Reason a project change is rejected. UI text from resx <c>Project_Problem_{name}</c>.</summary>
public enum ProjectProblemCode
{
    NotFound,
    NotAllowed,
    NameRequired,
    NameTooLong,
    DescriptionTooLong,
    OwnerRequired,

    /// <summary>The owner or a new member does not exist or is deactivated.</summary>
    UserInactive,
    /// <summary>Below 0 or more than 2 decimals.</summary>
    BudgetInvalid,
    PeriodInvalid,

    /// <summary>"May be overdrawn" set or changed without "Allow project overdrafts".</summary>
    OverdraftNotAllowed,

    /// <summary>Something is or was charged to the project.</summary>
    HasCharges,
}

public static class ProjectFields
{
    public const string General = "";
    public const string Name = ProjectHistory.Name;
    public const string Description = ProjectHistory.Description;
    public const string Owner = ProjectHistory.Owner;
    public const string Members = ProjectHistory.Members;
    public const string Budget = ProjectHistory.Budget;
    public const string Period = ProjectHistory.Period;
    public const string MayOverdraw = ProjectHistory.MayOverdraw;
    public const string PurposeMode = ProjectHistory.PurposeMode;
}

public sealed record ProjectProblem(ProjectProblemCode Code, string Field = ProjectFields.General);

public sealed record ProjectResult(IReadOnlyList<ProjectProblem> Problems, int? Id = null)
{
    public bool Succeeded => Problems.Count == 0;

    public static ProjectResult Fail(ProjectProblemCode code, string field = ProjectFields.General) => new([new(code, field)]);
}

/// <summary>Values of the project form.</summary>
public sealed record ProjectInput(
    string Name,
    string? Description,
    string? OwnerId,
    IReadOnlyList<string> MemberIds,
    decimal Budget,
    DateOnly FirstDay,
    DateOnly LastDay,
    bool MayOverdraw,
    ProjectPurposeMode PurposeMode = ProjectPurposeMode.Required);

/// <summary>What the viewer may see of a project.</summary>
public enum ProjectAccess
{
    /// <summary>Data, budget and own charges.</summary>
    Member,

    /// <summary>Everything including all charges and the history (owner, creator).</summary>
    Full,

    /// <summary>Full access and changes ("manage projects").</summary>
    Manage,
}

public sealed record ProjectListItem(int Id, string Name, BookingPerson? Owner, DateOnly FirstDay, DateOnly LastDay, decimal Budget,
    decimal Remaining, bool Ended);

public sealed record ProjectHistoryEntry(int Id, DateTime At, BookingPerson? Actor, ProjectChangeKind Kind, IReadOnlyList<ProjectFieldChange> Fields);

/// <param name="People">User id → person for owner, creator, members and history lines; deleted accounts are missing.</param>
public sealed record ProjectDetails(
    Project Project,
    ProjectBalance Balance,
    ProjectAccess Access,
    IReadOnlyDictionary<string, BookingPerson> People,
    IReadOnlyList<ProjectHistoryEntry> History,
    bool CanChangeOverdraft)
{
    public BookingPerson? Owner => Project.OwnerId is { } id ? People.GetValueOrDefault(id) : null;

    public BookingPerson? Creator => Project.CreatedById is { } id ? People.GetValueOrDefault(id) : null;

    public IReadOnlyList<BookingPerson> Members => Project.Members.Select(m => People.GetValueOrDefault(m.UserId)).OfType<BookingPerson>()
        .OrderBy(p => p.UserName, StringComparer.OrdinalIgnoreCase).ToList();
}

public enum ProjectChargeState
{
    Charged,
    Reserved,

    /// <summary>The booking or registration was cancelled or the waiting-list entry ended: the amount no longer counts.</summary>
    Released,

    /// <summary>A paid fee of an event on the project; adds to the budget.</summary>
    Income,
}

/// <summary>A charged booking or registration on the project page.</summary>
public sealed record ProjectChargeItem(DateTime Start, BookingPerson? User, int? BookingId, int? EventId, string Name, string? Purpose,
    decimal Amount, ProjectChargeState State)
{
    /// <summary>For a booking of an event: the event's name, shown instead of a user.</summary>
    public string? EventName { get; init; }

    /// <summary>Whether the viewer may open the booking page; bookings of events and registrations link to the event.</summary>
    public bool CanOpen { get; init; } = true;
}

/// <param name="From">First day of the start, inclusive.</param>
/// <param name="To">Last day of the start, inclusive.</param>
public sealed record ProjectChargeFilter(string? UserId = null, DateOnly? From = null, DateOnly? To = null);

/// <summary>
/// Projects with a budget (spec projects): creation ("create projects", afterwards read-only for the creator), administrative changes
/// ("manage projects"), visibility and the list of charges. Charging itself happens in the booking and registration services.
/// </summary>
public sealed class ProjectService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events)
{
    public async Task<bool> CanCreateAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        UserIdOf(actor) is { } id && (await permissions.HasPermissionAsync(id, Permissions.CreateProjects, ct)
                                      || await permissions.HasPermissionAsync(id, Permissions.ManageProjects, ct));

    public async Task<bool> CanSetOverdraftAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        UserIdOf(actor) is { } id && await permissions.HasPermissionAsync(id, Permissions.AllowProjectOverdrafts, ct);

    /// <summary>Whether <paramref name="userId"/> owns, is a member of or created a project (navigation entry for users without permission).</summary>
    public async Task<bool> HasOwnProjectsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Projects.AnyAsync(p => p.OwnerId == userId || p.CreatedById == userId || p.Members.Any(m => m.UserId == userId), ct);
    }

    /// <summary>Projects the user may view, by name; ended ones only with <paramref name="showEnded"/>.</summary>
    public async Task<List<ProjectListItem>> ListAsync(ClaimsPrincipal actor, bool showEnded, string? search, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return [];
        }

        var today = DateOnly.FromDateTime(clock.Now);
        var manage = await permissions.HasPermissionAsync(userId, Permissions.ManageProjects, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.Projects.AsNoTracking();
        if (!manage)
        {
            query = query.Where(p => p.OwnerId == userId || p.CreatedById == userId || p.Members.Any(m => m.UserId == userId));
        }

        if (!showEnded)
        {
            query = query.Where(p => p.LastDay >= today);
        }

        var projects = await query.OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
        var people = await PeopleAsync(db, projects.Select(p => p.OwnerId), ct);
        if (UserSearch.NormalizeTerm(search) is { } term)
        {
            projects = projects.Where(p => p.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                                           || (p.OwnerId is { } o && people.GetValueOrDefault(o) is { } owner
                                               && owner.Display.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        var balances = await ProjectCharges.BalancesAsync(db, projects.Select(p => p.Id).ToList(), ct);
        return projects.Select(p => new ProjectListItem(p.Id, p.Name, p.OwnerId is { } o ? people.GetValueOrDefault(o) : null,
            p.FirstDay, p.LastDay, p.Budget, balances[p.Id].Remaining, p.LastDay < today)).ToList();
    }

    /// <summary>The project with what the viewer may see of it; null = not found (also for users who may not view it).</summary>
    public async Task<ProjectDetails?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var project = await db.Projects.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null || await AccessAsync(userId, project, ct) is not { } access)
        {
            return null;
        }

        var history = access == ProjectAccess.Member
            ? []
            : await db.ProjectChanges.AsNoTracking().Where(c => c.ProjectId == id).OrderByDescending(c => c.At).ThenByDescending(c => c.Id).ToListAsync(ct);
        var ids = new List<string?> { project.OwnerId, project.CreatedById };
        ids.AddRange(project.Members.Select(m => m.UserId));
        ids.AddRange(history.Select(h => h.ActorId));
        ids.AddRange(history.SelectMany(h => h.Fields).Where(f => f.Field is ProjectHistory.Owner or ProjectHistory.Members)
            .SelectMany(f => f.Before.Concat(f.After)));
        var people = await PeopleAsync(db, ids, ct);
        var balance = (await ProjectCharges.BalancesAsync(db, [id], ct))[id];
        return new ProjectDetails(project, balance, access, people,
            history.Select(h => new ProjectHistoryEntry(h.Id, h.At, h.ActorId is { } a ? people.GetValueOrDefault(a) : null, h.Kind, h.Fields)).ToList(),
            await permissions.HasPermissionAsync(userId, Permissions.AllowProjectOverdrafts, ct));
    }

    /// <summary>
    /// Charges, reservations and released charges of the project, newest start first. Members get only their own; null if the user may not
    /// view the project.
    /// </summary>
    public async Task<List<ProjectChargeItem>?> GetChargesAsync(ClaimsPrincipal actor, int id, ProjectChargeFilter filter, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var project = await db.Projects.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null || await AccessAsync(userId, project, ct) is not { } access)
        {
            return null;
        }

        var onlyUser = access == ProjectAccess.Member ? userId : filter.UserId;
        var from = filter.From?.ToDateTime(TimeOnly.MinValue);
        var to = filter.To?.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var bookings = db.Bookings.AsNoTracking().Where(b => b.ProjectId == id);
        var registrations = db.EventRegistrations.AsNoTracking().Include(r => r.Event).Where(r => r.ProjectId == id);
        if (onlyUser is not null)
        {
            bookings = bookings.Where(b => b.UserId == onlyUser);
            registrations = registrations.Where(r => r.UserId == onlyUser);
        }

        if (from is not null)
        {
            bookings = bookings.Where(b => b.Start >= from);
            registrations = registrations.Where(r => r.Event!.Start >= from);
        }

        if (to is not null)
        {
            bookings = bookings.Where(b => b.Start < to);
            registrations = registrations.Where(r => r.Event!.Start < to);
        }

        var bookingList = await bookings.ToListAsync(ct);
        var registrationList = await registrations.ToListAsync(ct);
        var income = access == ProjectAccess.Member
            ? []
            : (await ProjectCharges.IncomeRegistrationsAsync(db, [id], ct)).Select(x => x.Registration)
                .Where(r => (filter.UserId is null || r.UserId == filter.UserId) && (from is null || r.Event!.Start >= from) && (to is null || r.Event!.Start < to))
                .ToList();
        var eventIds = bookingList.Select(b => b.EventId).OfType<int>().Distinct().ToList();
        var eventNames = await db.Events.AsNoTracking().Where(e => eventIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.Name, ct);
        var opensAll = await permissions.HasPermissionAsync(userId, Permissions.ViewBookings, ct)
                       || await permissions.HasPermissionAsync(userId, Permissions.CompleteBookings, ct);
        var people = await PeopleAsync(db, bookingList.Select(b => b.UserId).Concat(registrationList.Select(r => r.UserId)).Concat(income.Select(r => r.UserId)), ct);
        var items = bookingList.Select(b => new ProjectChargeItem(b.Start, b.UserId is { } u ? people.GetValueOrDefault(u) : null, b.Id, b.EventId,
                b.ResourceName, b.ProjectPurpose, b.Total, b.IsCancelled ? ProjectChargeState.Released : ProjectChargeState.Charged)
                {
                    EventName = b.EventId is { } eventId ? eventNames.GetValueOrDefault(eventId) : null,
                    CanOpen = b.EventId is not null || opensAll || b.UserId == userId,
                })
            .Concat(income.Select(r => new ProjectChargeItem(r.Event!.Start, r.UserId is { } u ? people.GetValueOrDefault(u) : null, null, r.EventId,
                r.Event.Name, null, r.Fee ?? 0m, ProjectChargeState.Income)))
            .Concat(registrationList.Select(r => new ProjectChargeItem(r.Event!.Start, r.UserId is { } u ? people.GetValueOrDefault(u) : null,
                null, r.EventId, r.Event.Name, r.ProjectPurpose, r.Fee ?? 0m, r.Status switch
                {
                    EventRegistrationStatus.Registered => ProjectChargeState.Charged,
                    EventRegistrationStatus.Waiting => ProjectChargeState.Reserved,
                    _ => ProjectChargeState.Released,
                })));
        return items.OrderByDescending(i => i.Start).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Owners, members and users who charged the project, for the user filter; null if the user may not see all charges.</summary>
    public async Task<List<BookingPerson>?> GetChargeUsersAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var project = await db.Projects.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (project is null || await AccessAsync(userId, project, ct) is not ProjectAccess.Full and not ProjectAccess.Manage)
        {
            return null;
        }

        var ids = await db.Bookings.Where(b => b.ProjectId == id).Select(b => b.UserId)
            .Concat(db.EventRegistrations.Where(r => r.ProjectId == id).Select(r => r.UserId)).Distinct().ToListAsync(ct);
        ids.Add(project.OwnerId);
        ids.AddRange(project.Members.Select(m => m.UserId));
        return (await PeopleAsync(db, ids, ct)).Values.OrderBy(p => p.UserName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<List<BookingPerson>> SearchUsersAsync(string? term, CancellationToken ct = default)
    {
        if (UserSearch.NormalizeTerm(term) is not { } normalized)
        {
            return [];
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await UserSearch.ActivePeopleAsync(db, normalized, ct);
    }

    /// <summary>Creates a project ("create projects" or "manage projects"); "may be overdrawn" needs "allow project overdrafts".</summary>
    public async Task<ProjectResult> CreateAsync(ClaimsPrincipal actor, ProjectInput input, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId || !await CanCreateAsync(actor, ct))
        {
            return ProjectResult.Fail(ProjectProblemCode.NotAllowed);
        }

        if (input.MayOverdraw && !await permissions.HasPermissionAsync(userId, Permissions.AllowProjectOverdrafts, ct))
        {
            return ProjectResult.Fail(ProjectProblemCode.OverdraftNotAllowed, ProjectFields.MayOverdraw);
        }

        var project = new Project { CreatedById = userId, CreatedAt = clock.UtcNow };
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var problems = await ValidateAsync(db, input, null, ct);
            if (problems.Count > 0)
            {
                return new ProjectResult(problems);
            }

            Apply(project, input);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Projects.Add(project);
            await db.SaveChangesAsync(ct);
            db.ProjectChanges.Add(new ProjectChange { ProjectId = project.Id, At = clock.UtcNow, ActorId = userId, Kind = ProjectChangeKind.Created });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Projects.Created, project, null, ct);
        return new ProjectResult([], project.Id);
    }

    /// <summary>Changes any field ("manage projects"); changing "may be overdrawn" also needs "allow project overdrafts".</summary>
    public async Task<ProjectResult> ChangeAsync(ClaimsPrincipal actor, int id, ProjectInput input, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return ProjectResult.Fail(ProjectProblemCode.NotAllowed);
        }

        if (!await permissions.HasPermissionAsync(userId, Permissions.ManageProjects, ct))
        {
            return ProjectResult.Fail(ProjectProblemCode.NotAllowed);
        }

        Project project;
        List<ProjectFieldChange> fields;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.Projects.Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (loaded is null)
            {
                return ProjectResult.Fail(ProjectProblemCode.NotFound);
            }

            if (loaded.MayOverdraw != input.MayOverdraw && !await permissions.HasPermissionAsync(userId, Permissions.AllowProjectOverdrafts, ct))
            {
                return ProjectResult.Fail(ProjectProblemCode.OverdraftNotAllowed, ProjectFields.MayOverdraw);
            }

            var problems = await ValidateAsync(db, input, loaded, ct);
            if (problems.Count > 0)
            {
                return new ProjectResult(problems);
            }

            project = loaded;
            var before = ProjectHistory.Snapshot(project);
            Apply(project, input);
            fields = ProjectHistory.Compare(before, ProjectHistory.Snapshot(project));
            if (fields.Count == 0)
            {
                return new ProjectResult([], id);
            }

            db.ProjectChanges.Add(new ProjectChange { ProjectId = id, At = clock.UtcNow, ActorId = userId, Kind = ProjectChangeKind.Changed, Fields = fields });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Projects.Changed, project, fields.Select(f => f.Field).ToList(), ct);
        return new ProjectResult([], id);
    }

    /// <summary>Deletes a project with its history ("manage projects") if nothing is or was charged to it.</summary>
    public async Task<ProjectResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId || !await permissions.HasPermissionAsync(userId, Permissions.ManageProjects, ct))
        {
            return ProjectResult.Fail(ProjectProblemCode.NotAllowed);
        }

        Project project;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.Projects.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (loaded is null)
            {
                return ProjectResult.Fail(ProjectProblemCode.NotFound);
            }

            if (await db.Bookings.AnyAsync(b => b.ProjectId == id, ct) || await db.EventRegistrations.AnyAsync(r => r.ProjectId == id, ct)
                || await db.Payments.AnyAsync(p => p.ProjectId == id, ct) || await db.Events.AnyAsync(e => e.ProjectId == id, ct))
            {
                return ProjectResult.Fail(ProjectProblemCode.HasCharges);
            }

            project = loaded;
            db.Projects.Remove(project);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Projects.Deleted, project, null, ct);
        return new ProjectResult([], id);
    }

    private async Task<ProjectAccess?> AccessAsync(string userId, Project project, CancellationToken ct)
    {
        if (await permissions.HasPermissionAsync(userId, Permissions.ManageProjects, ct))
        {
            return ProjectAccess.Manage;
        }

        if (project.OwnerId == userId || project.CreatedById == userId)
        {
            return ProjectAccess.Full;
        }

        return project.Members.Any(m => m.UserId == userId) ? ProjectAccess.Member : null;
    }

    private static async Task<List<ProjectProblem>> ValidateAsync(ApplicationDbContext db, ProjectInput input, Project? current, CancellationToken ct)
    {
        var problems = new List<ProjectProblem>();
        var name = input.Name.Trim();
        if (name.Length == 0)
        {
            problems.Add(new(ProjectProblemCode.NameRequired, ProjectFields.Name));
        }
        else if (name.Length > Project.NameMaxLength)
        {
            problems.Add(new(ProjectProblemCode.NameTooLong, ProjectFields.Name));
        }

        if (input.Description?.Trim().Length > Project.DescriptionMaxLength)
        {
            problems.Add(new(ProjectProblemCode.DescriptionTooLong, ProjectFields.Description));
        }

        if (input.Budget < 0 || decimal.Round(input.Budget, 2) != input.Budget)
        {
            problems.Add(new(ProjectProblemCode.BudgetInvalid, ProjectFields.Budget));
        }

        if (input.LastDay < input.FirstDay)
        {
            problems.Add(new(ProjectProblemCode.PeriodInvalid, ProjectFields.Period));
        }

        if (string.IsNullOrEmpty(input.OwnerId))
        {
            problems.Add(new(ProjectProblemCode.OwnerRequired, ProjectFields.Owner));
        }

        // The owner and new members must be active accounts; members the project already has may stay after a deactivation.
        var existing = current?.Members.Select(m => m.UserId).ToHashSet() ?? [];
        var check = input.MemberIds.Where(m => !existing.Contains(m)).Distinct().ToList();
        var active = await db.Users.AsNoTracking().Where(u => !u.IsDeactivated && (u.Id == input.OwnerId || check.Contains(u.Id)))
            .Select(u => u.Id).ToListAsync(ct);
        if (!string.IsNullOrEmpty(input.OwnerId) && input.OwnerId != current?.OwnerId && !active.Contains(input.OwnerId))
        {
            problems.Add(new(ProjectProblemCode.UserInactive, ProjectFields.Owner));
        }

        if (check.Any(m => !active.Contains(m)))
        {
            problems.Add(new(ProjectProblemCode.UserInactive, ProjectFields.Members));
        }

        return problems;
    }

    private static void Apply(Project project, ProjectInput input)
    {
        project.Name = input.Name.Trim();
        project.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        project.OwnerId = input.OwnerId;
        project.Budget = input.Budget;
        project.FirstDay = input.FirstDay;
        project.LastDay = input.LastDay;
        project.MayOverdraw = input.MayOverdraw;
        project.PurposeMode = Enum.IsDefined(input.PurposeMode) ? input.PurposeMode : ProjectPurposeMode.Required;
        var ids = input.MemberIds.Distinct().ToHashSet();
        project.Members.RemoveAll(m => !ids.Contains(m.UserId));
        foreach (var id in ids.Where(id => project.Members.All(m => m.UserId != id)))
        {
            project.Members.Add(new ProjectMember { ProjectId = project.Id, UserId = id });
        }
    }

    private Task RecordAsync(ClaimsPrincipal actor, string type, Project project, IReadOnlyList<string>? fields, CancellationToken ct) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Projects, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.Project, project.Id.ToString(CultureInfo.InvariantCulture), project.Name),
            fields is null ? null : new Dictionary<string, string> { [EventDetailKeys.Fields] = string.Join(", ", fields) }), ct);

    private static async Task<Dictionary<string, BookingPerson>> PeopleAsync(ApplicationDbContext db, IEnumerable<string?> ids, CancellationToken ct)
    {
        var list = ids.OfType<string>().Distinct().ToList();
        return await db.Users.AsNoTracking().Where(u => list.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), ct);
    }

    private static string? UserIdOf(ClaimsPrincipal actor) => actor.FindFirstValue(ClaimTypes.NameIdentifier);
}
