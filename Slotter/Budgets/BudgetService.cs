using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;

namespace Slotter.Budgets;

/// <summary>Reason a budget change is rejected. UI text from resx <c>Budget_Problem_{name}</c>.</summary>
public enum BudgetProblemCode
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
    AmountInvalid,
    PeriodInvalid,

    /// <summary>"May be overdrawn" set or changed without "Allow budget overdrafts".</summary>
    OverdraftNotAllowed,

    /// <summary>Something is or was charged to the budget.</summary>
    HasCharges,
}

public static class BudgetFields
{
    public const string General = "";
    public const string Name = BudgetHistory.Name;
    public const string Description = BudgetHistory.Description;
    public const string Owner = BudgetHistory.Owner;
    public const string Members = BudgetHistory.Members;
    public const string Amount = BudgetHistory.Amount;
    public const string Period = BudgetHistory.Period;
    public const string MayOverdraw = BudgetHistory.MayOverdraw;
    public const string PurposeMode = BudgetHistory.PurposeMode;
}

public sealed record BudgetProblem(BudgetProblemCode Code, string Field = BudgetFields.General);

public sealed record BudgetResult(IReadOnlyList<BudgetProblem> Problems, int? Id = null)
{
    public bool Succeeded => Problems.Count == 0;

    public static BudgetResult Fail(BudgetProblemCode code, string field = BudgetFields.General) => new([new(code, field)]);
}

/// <summary>Values of the budget form.</summary>
public sealed record BudgetInput(
    string Name,
    string? Description,
    string? OwnerId,
    IReadOnlyList<string> MemberIds,
    decimal Amount,
    DateOnly FirstDay,
    DateOnly LastDay,
    bool MayOverdraw,
    BudgetPurposeMode PurposeMode = BudgetPurposeMode.Required);

/// <summary>What the viewer may see of a budget.</summary>
public enum BudgetAccess
{
    /// <summary>Data, budget and own charges.</summary>
    Member,

    /// <summary>Everything including all charges and the history (owner, creator).</summary>
    Full,

    /// <summary>Full access and changes ("manage budgets").</summary>
    Manage,
}

public sealed record BudgetListItem(int Id, string Name, BookingPerson? Owner, DateOnly FirstDay, DateOnly LastDay, decimal Amount,
    decimal Remaining, bool Ended);

public sealed record BudgetHistoryEntry(int Id, DateTime At, BookingPerson? Actor, BudgetChangeKind Kind, IReadOnlyList<BudgetFieldChange> Fields);

/// <param name="People">User id → person for owner, creator, members and history lines; deleted accounts are missing.</param>
public sealed record BudgetDetails(
    Budget Budget,
    BudgetBalance Balance,
    BudgetAccess Access,
    IReadOnlyDictionary<string, BookingPerson> People,
    IReadOnlyList<BudgetHistoryEntry> History,
    bool CanChangeOverdraft)
{
    public BookingPerson? Owner => Budget.OwnerId is { } id ? People.GetValueOrDefault(id) : null;

    public BookingPerson? Creator => Budget.CreatedById is { } id ? People.GetValueOrDefault(id) : null;

    public IReadOnlyList<BookingPerson> Members => Budget.Members.Select(m => People.GetValueOrDefault(m.UserId)).OfType<BookingPerson>()
        .OrderBy(p => p.UserName, StringComparer.OrdinalIgnoreCase).ToList();
}

public enum BudgetChargeState
{
    Charged,
    Reserved,

    /// <summary>The booking or registration was cancelled or the waiting-list entry ended: the amount no longer counts.</summary>
    Released,

    /// <summary>A paid fee of an event on the budget; adds to the budget.</summary>
    Income,
}

/// <summary>A charged booking or registration on the budget page.</summary>
public sealed record BudgetChargeItem(DateTime Start, BookingPerson? User, int? BookingId, int? EventId, string Name, string? Purpose,
    decimal Amount, BudgetChargeState State)
{
    /// <summary>For a booking of an event: the event's name, shown instead of a user.</summary>
    public string? EventName { get; init; }

    /// <summary>Whether the viewer may open the booking page; bookings of events and registrations link to the event.</summary>
    public bool CanOpen { get; init; } = true;
}

/// <param name="From">First day of the start, inclusive.</param>
/// <param name="To">Last day of the start, inclusive.</param>
public sealed record BudgetChargeFilter(string? UserId = null, DateOnly? From = null, DateOnly? To = null);

/// <summary>
/// Budgets with a budget (spec budgets): creation ("create budgets", afterwards read-only for the creator), administrative changes
/// ("manage budgets"), visibility and the list of charges. Charging itself happens in the booking and registration services.
/// </summary>
public sealed class BudgetService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PermissionStore permissions,
    LocalClock clock,
    IEventRecorder events)
{
    public async Task<bool> CanCreateAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        UserIdOf(actor) is { } id && (await permissions.HasPermissionAsync(id, Permissions.CreateBudgets, ct)
                                      || await permissions.HasPermissionAsync(id, Permissions.ManageBudgets, ct));

    public async Task<bool> CanSetOverdraftAsync(ClaimsPrincipal actor, CancellationToken ct = default) =>
        UserIdOf(actor) is { } id && await permissions.HasPermissionAsync(id, Permissions.AllowBudgetOverdrafts, ct);

    /// <summary>Whether <paramref name="userId"/> owns, is a member of or created a budget (navigation entry for users without permission).</summary>
    public async Task<bool> HasOwnBudgetsAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Budgets.AnyAsync(p => p.OwnerId == userId || p.CreatedById == userId || p.Members.Any(m => m.UserId == userId), ct);
    }

    /// <summary>Budgets the user may view, by name; ended ones only with <paramref name="showEnded"/>.</summary>
    public async Task<List<BudgetListItem>> ListAsync(ClaimsPrincipal actor, bool showEnded, string? search, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return [];
        }

        var today = DateOnly.FromDateTime(clock.Now);
        var manage = await permissions.HasPermissionAsync(userId, Permissions.ManageBudgets, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var query = db.Budgets.AsNoTracking();
        if (!manage)
        {
            query = query.Where(p => p.OwnerId == userId || p.CreatedById == userId || p.Members.Any(m => m.UserId == userId));
        }

        if (!showEnded)
        {
            query = query.Where(p => p.LastDay >= today);
        }

        var budgets = await query.OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
        var people = await PeopleAsync(db, budgets.Select(p => p.OwnerId), ct);
        if (UserSearch.NormalizeTerm(search) is { } term)
        {
            budgets = budgets.Where(p => p.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                                           || (p.OwnerId is { } o && people.GetValueOrDefault(o) is { } owner
                                               && owner.Display.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        var balances = await BudgetCharges.BalancesAsync(db, budgets.Select(p => p.Id).ToList(), ct);
        return budgets.Select(p => new BudgetListItem(p.Id, p.Name, p.OwnerId is { } o ? people.GetValueOrDefault(o) : null,
            p.FirstDay, p.LastDay, p.Amount, balances[p.Id].Remaining, p.LastDay < today)).ToList();
    }

    /// <summary>The budget with what the viewer may see of it; null = not found (also for users who may not view it).</summary>
    public async Task<BudgetDetails?> GetAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var budget = await db.Budgets.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (budget is null || await AccessAsync(userId, budget, ct) is not { } access)
        {
            return null;
        }

        var history = access == BudgetAccess.Member
            ? []
            : await db.BudgetChanges.AsNoTracking().Where(c => c.BudgetId == id).OrderByDescending(c => c.At).ThenByDescending(c => c.Id).ToListAsync(ct);
        var ids = new List<string?> { budget.OwnerId, budget.CreatedById };
        ids.AddRange(budget.Members.Select(m => m.UserId));
        ids.AddRange(history.Select(h => h.ActorId));
        ids.AddRange(history.SelectMany(h => h.Fields).Where(f => f.Field is BudgetHistory.Owner or BudgetHistory.Members)
            .SelectMany(f => f.Before.Concat(f.After)));
        var people = await PeopleAsync(db, ids, ct);
        var balance = (await BudgetCharges.BalancesAsync(db, [id], ct))[id];
        return new BudgetDetails(budget, balance, access, people,
            history.Select(h => new BudgetHistoryEntry(h.Id, h.At, h.ActorId is { } a ? people.GetValueOrDefault(a) : null, h.Kind, h.Fields)).ToList(),
            await permissions.HasPermissionAsync(userId, Permissions.AllowBudgetOverdrafts, ct));
    }

    /// <summary>
    /// Charges, reservations and released charges of the budget, newest start first. Members get only their own; null if the user may not
    /// view the budget.
    /// </summary>
    public async Task<List<BudgetChargeItem>?> GetChargesAsync(ClaimsPrincipal actor, int id, BudgetChargeFilter filter, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var budget = await db.Budgets.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (budget is null || await AccessAsync(userId, budget, ct) is not { } access)
        {
            return null;
        }

        var onlyUser = access == BudgetAccess.Member ? userId : filter.UserId;
        var from = filter.From?.ToDateTime(TimeOnly.MinValue);
        var to = filter.To?.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var bookings = db.Bookings.AsNoTracking().Where(b => b.BudgetId == id);
        var registrations = db.EventRegistrations.AsNoTracking().Include(r => r.Event).Where(r => r.BudgetId == id);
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
        var income = access == BudgetAccess.Member
            ? []
            : (await BudgetCharges.IncomeRegistrationsAsync(db, [id], ct)).Select(x => x.Registration)
                .Where(r => (filter.UserId is null || r.UserId == filter.UserId) && (from is null || r.Event!.Start >= from) && (to is null || r.Event!.Start < to))
                .ToList();
        var eventIds = bookingList.Select(b => b.EventId).OfType<int>().Distinct().ToList();
        var eventNames = await db.Events.AsNoTracking().Where(e => eventIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.Name, ct);
        var opensAll = await permissions.HasPermissionAsync(userId, Permissions.ViewBookings, ct)
                       || await permissions.HasPermissionAsync(userId, Permissions.CompleteBookings, ct);
        var people = await PeopleAsync(db, bookingList.Select(b => b.UserId).Concat(registrationList.Select(r => r.UserId)).Concat(income.Select(r => r.UserId)), ct);
        var items = bookingList.Select(b => new BudgetChargeItem(b.Start, b.UserId is { } u ? people.GetValueOrDefault(u) : null, b.Id, b.EventId,
                b.ResourceName, b.BudgetPurpose, b.Total, b.IsCancelled ? BudgetChargeState.Released : BudgetChargeState.Charged)
                {
                    EventName = b.EventId is { } eventId ? eventNames.GetValueOrDefault(eventId) : null,
                    CanOpen = b.EventId is not null || opensAll || b.UserId == userId,
                })
            .Concat(income.Select(r => new BudgetChargeItem(r.Event!.Start, r.UserId is { } u ? people.GetValueOrDefault(u) : null, null, r.EventId,
                r.Event.Name, null, r.Fee ?? 0m, BudgetChargeState.Income)))
            .Concat(registrationList.Select(r => new BudgetChargeItem(r.Event!.Start, r.UserId is { } u ? people.GetValueOrDefault(u) : null,
                null, r.EventId, r.Event.Name, r.BudgetPurpose, r.Fee ?? 0m, r.Status switch
                {
                    EventRegistrationStatus.Registered => BudgetChargeState.Charged,
                    EventRegistrationStatus.Waiting => BudgetChargeState.Reserved,
                    _ => BudgetChargeState.Released,
                })));
        return items.OrderByDescending(i => i.Start).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Owners, members and users who charged the budget, for the user filter; null if the user may not see all charges.</summary>
    public async Task<List<BookingPerson>?> GetChargeUsersAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return null;
        }

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var budget = await db.Budgets.AsNoTracking().Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (budget is null || await AccessAsync(userId, budget, ct) is not BudgetAccess.Full and not BudgetAccess.Manage)
        {
            return null;
        }

        var ids = await db.Bookings.Where(b => b.BudgetId == id).Select(b => b.UserId)
            .Concat(db.EventRegistrations.Where(r => r.BudgetId == id).Select(r => r.UserId)).Distinct().ToListAsync(ct);
        ids.Add(budget.OwnerId);
        ids.AddRange(budget.Members.Select(m => m.UserId));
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

    /// <summary>Creates a budget ("create budgets" or "manage budgets"); "may be overdrawn" needs "allow budget overdrafts".</summary>
    public async Task<BudgetResult> CreateAsync(ClaimsPrincipal actor, BudgetInput input, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId || !await CanCreateAsync(actor, ct))
        {
            return BudgetResult.Fail(BudgetProblemCode.NotAllowed);
        }

        if (input.MayOverdraw && !await permissions.HasPermissionAsync(userId, Permissions.AllowBudgetOverdrafts, ct))
        {
            return BudgetResult.Fail(BudgetProblemCode.OverdraftNotAllowed, BudgetFields.MayOverdraw);
        }

        var budget = new Budget { CreatedById = userId, CreatedAt = clock.UtcNow };
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var problems = await ValidateAsync(db, input, null, ct);
            if (problems.Count > 0)
            {
                return new BudgetResult(problems);
            }

            Apply(budget, input);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Budgets.Add(budget);
            await db.SaveChangesAsync(ct);
            db.BudgetChanges.Add(new BudgetChange { BudgetId = budget.Id, At = clock.UtcNow, ActorId = userId, Kind = BudgetChangeKind.Created });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Budgets.Created, budget, null, ct);
        return new BudgetResult([], budget.Id);
    }

    /// <summary>Changes any field ("manage budgets"); changing "may be overdrawn" also needs "allow budget overdrafts".</summary>
    public async Task<BudgetResult> ChangeAsync(ClaimsPrincipal actor, int id, BudgetInput input, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId)
        {
            return BudgetResult.Fail(BudgetProblemCode.NotAllowed);
        }

        if (!await permissions.HasPermissionAsync(userId, Permissions.ManageBudgets, ct))
        {
            return BudgetResult.Fail(BudgetProblemCode.NotAllowed);
        }

        Budget budget;
        List<BudgetFieldChange> fields;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.Budgets.Include(p => p.Members).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (loaded is null)
            {
                return BudgetResult.Fail(BudgetProblemCode.NotFound);
            }

            if (loaded.MayOverdraw != input.MayOverdraw && !await permissions.HasPermissionAsync(userId, Permissions.AllowBudgetOverdrafts, ct))
            {
                return BudgetResult.Fail(BudgetProblemCode.OverdraftNotAllowed, BudgetFields.MayOverdraw);
            }

            var problems = await ValidateAsync(db, input, loaded, ct);
            if (problems.Count > 0)
            {
                return new BudgetResult(problems);
            }

            budget = loaded;
            var before = BudgetHistory.Snapshot(budget);
            Apply(budget, input);
            fields = BudgetHistory.Compare(before, BudgetHistory.Snapshot(budget));
            if (fields.Count == 0)
            {
                return new BudgetResult([], id);
            }

            db.BudgetChanges.Add(new BudgetChange { BudgetId = id, At = clock.UtcNow, ActorId = userId, Kind = BudgetChangeKind.Changed, Fields = fields });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Budgets.Changed, budget, fields.Select(f => f.Field).ToList(), ct);
        return new BudgetResult([], id);
    }

    /// <summary>Deletes a budget with its history ("manage budgets") if nothing is or was charged to it.</summary>
    public async Task<BudgetResult> DeleteAsync(ClaimsPrincipal actor, int id, CancellationToken ct = default)
    {
        if (UserIdOf(actor) is not { } userId || !await permissions.HasPermissionAsync(userId, Permissions.ManageBudgets, ct))
        {
            return BudgetResult.Fail(BudgetProblemCode.NotAllowed);
        }

        Budget budget;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var loaded = await db.Budgets.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (loaded is null)
            {
                return BudgetResult.Fail(BudgetProblemCode.NotFound);
            }

            if (await db.Bookings.AnyAsync(b => b.BudgetId == id, ct) || await db.EventRegistrations.AnyAsync(r => r.BudgetId == id, ct)
                || await db.Payments.AnyAsync(p => p.BudgetId == id, ct) || await db.Events.AnyAsync(e => e.BudgetId == id, ct))
            {
                return BudgetResult.Fail(BudgetProblemCode.HasCharges);
            }

            budget = loaded;
            db.Budgets.Remove(budget);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        await RecordAsync(actor, EventTypes.Budgets.Deleted, budget, null, ct);
        return new BudgetResult([], id);
    }

    private async Task<BudgetAccess?> AccessAsync(string userId, Budget budget, CancellationToken ct)
    {
        if (await permissions.HasPermissionAsync(userId, Permissions.ManageBudgets, ct))
        {
            return BudgetAccess.Manage;
        }

        if (budget.OwnerId == userId || budget.CreatedById == userId)
        {
            return BudgetAccess.Full;
        }

        return budget.Members.Any(m => m.UserId == userId) ? BudgetAccess.Member : null;
    }

    private static async Task<List<BudgetProblem>> ValidateAsync(ApplicationDbContext db, BudgetInput input, Budget? current, CancellationToken ct)
    {
        var problems = new List<BudgetProblem>();
        var name = input.Name.Trim();
        if (name.Length == 0)
        {
            problems.Add(new(BudgetProblemCode.NameRequired, BudgetFields.Name));
        }
        else if (name.Length > Budget.NameMaxLength)
        {
            problems.Add(new(BudgetProblemCode.NameTooLong, BudgetFields.Name));
        }

        if (input.Description?.Trim().Length > Budget.DescriptionMaxLength)
        {
            problems.Add(new(BudgetProblemCode.DescriptionTooLong, BudgetFields.Description));
        }

        if (input.Amount < 0 || decimal.Round(input.Amount, 2) != input.Amount)
        {
            problems.Add(new(BudgetProblemCode.AmountInvalid, BudgetFields.Amount));
        }

        if (input.LastDay < input.FirstDay)
        {
            problems.Add(new(BudgetProblemCode.PeriodInvalid, BudgetFields.Period));
        }

        if (string.IsNullOrEmpty(input.OwnerId))
        {
            problems.Add(new(BudgetProblemCode.OwnerRequired, BudgetFields.Owner));
        }

        // The owner and new members must be active accounts; members the budget already has may stay after a deactivation.
        var existing = current?.Members.Select(m => m.UserId).ToHashSet() ?? [];
        var check = input.MemberIds.Where(m => !existing.Contains(m)).Distinct().ToList();
        var active = await db.Users.AsNoTracking().Where(u => !u.IsDeactivated && (u.Id == input.OwnerId || check.Contains(u.Id)))
            .Select(u => u.Id).ToListAsync(ct);
        if (!string.IsNullOrEmpty(input.OwnerId) && input.OwnerId != current?.OwnerId && !active.Contains(input.OwnerId))
        {
            problems.Add(new(BudgetProblemCode.UserInactive, BudgetFields.Owner));
        }

        if (check.Any(m => !active.Contains(m)))
        {
            problems.Add(new(BudgetProblemCode.UserInactive, BudgetFields.Members));
        }

        return problems;
    }

    private static void Apply(Budget budget, BudgetInput input)
    {
        budget.Name = input.Name.Trim();
        budget.Description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        budget.OwnerId = input.OwnerId;
        budget.Amount = input.Amount;
        budget.FirstDay = input.FirstDay;
        budget.LastDay = input.LastDay;
        budget.MayOverdraw = input.MayOverdraw;
        budget.PurposeMode = Enum.IsDefined(input.PurposeMode) ? input.PurposeMode : BudgetPurposeMode.Required;
        var ids = input.MemberIds.Distinct().ToHashSet();
        budget.Members.RemoveAll(m => !ids.Contains(m.UserId));
        foreach (var id in ids.Where(id => budget.Members.All(m => m.UserId != id)))
        {
            budget.Members.Add(new BudgetMember { BudgetId = budget.Id, UserId = id });
        }
    }

    private Task RecordAsync(ClaimsPrincipal actor, string type, Budget budget, IReadOnlyList<string>? fields, CancellationToken ct) =>
        events.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Budgets, type, EventActor.From(actor),
            new EventSubject(SubjectTypes.Budget, budget.Id.ToString(CultureInfo.InvariantCulture), budget.Name),
            fields is null ? null : new Dictionary<string, string> { [EventDetailKeys.Fields] = string.Join(", ", fields) }), ct);

    private static async Task<Dictionary<string, BookingPerson>> PeopleAsync(ApplicationDbContext db, IEnumerable<string?> ids, CancellationToken ct)
    {
        var list = ids.OfType<string>().Distinct().ToList();
        return await db.Users.AsNoTracking().Where(u => list.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new BookingPerson(u.Id, u.UserName ?? u.Id, UserSearch.FullName(u.FirstName, u.LastName)), ct);
    }

    private static string? UserIdOf(ClaimsPrincipal actor) => actor.FindFirstValue(ClaimTypes.NameIdentifier);
}
