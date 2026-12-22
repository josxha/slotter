using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.DataCleanup;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Materials;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Data cleanup through <see cref="DataCleanupService"/>. The caller is the administrator unless a step names one; "one year ago" is the
/// cutoff 2029-01-14 (today is Monday 2030-01-14). Past bookings are of "Laser cutter", Monday 13:00–14:00 of the week meant.
/// </summary>
[Binding]
[Scope(Feature = "data-cleanup")]
public sealed class DataCleanupSteps(SlotterDriver driver, ServiceSteps service, MaterialData materials)
{
    private const int TwoYears = -728;
    private DataCleanupResult? _result;
    private readonly List<int> _bookings = [];
    private int? _event;
    private int? _blocked;
    private Dictionary<int, (int Count, string? UserId)> _before = [];

    private DateOnly Today => DateOnly.FromDateTime(driver.Server.Today);

    private DateOnly OneYearAgo => Today.AddYears(-1);

    private async Task UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, permissions.Length == 0 ? [Permissions.BookResources] : permissions, act: false);
        }
    }

    private async Task<DataCleanupResult> RunAsync(DataCleanupSection section, DateOnly cutoff, DataCleanupMode mode = DataCleanupMode.Delete,
        ClaimsPrincipal? actor = null, bool preview = false)
    {
        actor ??= await driver.AdministratorAsync();
        var request = new DataCleanupRequest(section, mode, cutoff);
        return _result = await driver.WithAsync<DataCleanupService, DataCleanupResult>(s => preview ? s.PreviewAsync(actor, request) : s.RunAsync(actor, request));
    }

    private async Task<int> PastBookingAsync(string userName, int days, string? note = null)
    {
        await UserAsync(userName);
        await driver.CreateResourceAsync("Laser cutter");
        var id = await driver.BookAsync(userName, "Laser cutter", driver.Day(days, 13), driver.Day(days, 14), note: note);
        _bookings.Add(id);
        return id;
    }

    private async Task InactiveAsync(string userName, params string[] permissions)
    {
        await UserAsync(userName, permissions);
        await driver.UpdateUserAsync(userName, u => u.LastActivityAt = driver.Day(TwoYears, 9).ToUniversalTime());
    }

    private async Task<bool> UserExistsAsync(string userName)
    {
        await using var db = await driver.DbAsync();
        return await db.Users.AnyAsync(u => u.UserName == userName);
    }

    /// <summary>Remembers the state the "nothing is deleted" steps compare with.</summary>
    private async Task SnapshotAsync()
    {
        await using var db = await driver.DbAsync();
        _before = await db.Bookings.ToDictionaryAsync(b => b.Id, b => (b.ResourceId, b.UserId));
        _before[-1] = (await db.Users.CountAsync(), null);
    }

    private async Task ExpectUnchangedAsync()
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(_before.Where(b => b.Key >= 0).OrderBy(b => b.Key), (await db.Bookings.ToDictionaryAsync(b => b.Id, b => (b.ResourceId, b.UserId))).OrderBy(b => b.Key));
        Assert.Equal(_before[-1].Count, await db.Users.CountAsync());
    }

    private void ExpectRejected(DataCleanupProblem problem)
    {
        Assert.False(_result!.Succeeded, "The cleanup ran.");
        Assert.Equal(problem, _result.Problem);
    }

    private async Task<BookingDetails> BookingAsync(int id) =>
        (await driver.WithAsync<BookingService, BookingDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id)))!;

    // --- Permissions and cutoff ---

    [When(@"^a user without ""Clean up data"" runs a cleanup$")]
    public async Task WithoutPermission()
    {
        await PastBookingAsync("jdoe", TwoYears);
        await InactiveAsync("ben");
        await UserAsync("anna", [.. Permissions.All.Where(p => p != Permissions.CleanUpData)]);
        await SnapshotAsync();
        foreach (var section in Enum.GetValues<DataCleanupSection>())
        {
            await RunAsync(section, OneYearAgo, actor: driver.Principal("anna"));
            ExpectRejected(DataCleanupProblem.NotPermitted);
        }
    }

    [Then(@"^the cleanup is rejected and nothing is deleted$")]
    public async Task RejectedNothingDeleted()
    {
        ExpectRejected(DataCleanupProblem.NotPermitted);
        await ExpectUnchangedAsync();
    }

    [Given(@"^""(\w+)"" has ""Clean up data"" but not ""Manage users""$")]
    public async Task CleanUpOnly(string userName)
    {
        await UserAsync(userName, Permissions.CleanUpData);
        await InactiveAsync("ben");
        await SnapshotAsync();
    }

    [When(@"^""(\w+)"" runs the accounts section$")]
    public Task RunsAccounts(string userName) => RunAsync(DataCleanupSection.Accounts, OneYearAgo, actor: driver.Principal(userName));

    [When(@"^a cleanup is run with tomorrow as cutoff$")]
    public async Task Tomorrow()
    {
        await PastBookingAsync("jdoe", -7);
        await SnapshotAsync();
        await RunAsync(DataCleanupSection.Bookings, Today.AddDays(1));
    }

    [Then(@"^it is rejected and nothing is deleted$")]
    public async Task ItIsRejected()
    {
        Assert.False(_result!.Succeeded);
        Assert.Contains(_result.Problem, new DataCleanupProblem?[] { DataCleanupProblem.CutoffInFuture, DataCleanupProblem.CutoffTooRecent });
        await ExpectUnchangedAsync();
    }

    [When(@"^the accounts section is run with a cutoff 10 days ago$")]
    public async Task RecentAccounts()
    {
        await UserAsync("ben");
        await driver.UpdateUserAsync("ben", u => u.LastActivityAt = driver.Day(-20, 9).ToUniversalTime());
        await SnapshotAsync();
        await RunAsync(DataCleanupSection.Accounts, Today.AddDays(-10));
        ExpectRejected(DataCleanupProblem.CutoffTooRecent);
    }

    // --- Preview ---

    [Given(@"^(\d+) bookings ended before the cutoff$")]
    public async Task EndedBefore(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await PastBookingAsync($"user{i + 1}", TwoYears + 7 * i);
        }

        await PastBookingAsync("jdoe", -7);
    }

    [When(@"^the bookings section is previewed$")]
    public async Task Previews()
    {
        await SnapshotAsync();
        await RunAsync(DataCleanupSection.Bookings, OneYearAgo, preview: true);
    }

    [Then(@"^the count is (\d+) and the bookings are unchanged$")]
    public async Task CountUnchanged(int count)
    {
        Assert.Equal(new DataCleanupResult(count), _result);
        await ExpectUnchangedAsync();
    }

    // --- Accounts ---

    [Given(@"^""(\w+)"" was last active two years ago and has a past booking$")]
    public async Task InactiveWithBooking(string userName)
    {
        await PastBookingAsync(userName, TwoYears);
        await InactiveAsync(userName);
    }

    [When(@"^inactive accounts before one year ago are cleaned up with ""keep owned data""$")]
    public Task CleanKeep() => RunAsync(DataCleanupSection.Accounts, OneYearAgo, DataCleanupMode.Anonymize);

    [Then(@"^""(\w+)"" no longer exists and the booking shows ""deleted user""$")]
    public async Task GoneWithBooking(string userName)
    {
        Assert.Equal(new DataCleanupResult(1), _result);
        Assert.False(await UserExistsAsync(userName));
        var booking = await BookingAsync(_bookings.Single());
        Assert.Null(booking.User);
        Assert.Null(booking.Booking.UserId);
    }

    [Given(@"^administrator ""(\w+)"" was last active two years ago$")]
    public async Task InactiveAdministrator(string userName)
    {
        await InactiveAsync(userName);
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<RoleService, RoleResult>(s =>
            s.AddMemberAsync(admin, ApplicationDbContext.AdministratorRoleId, driver.User(userName).Id))).Succeeded);
        await InactiveAsync("ben");
    }

    [When(@"^inactive accounts before one year ago are cleaned up$")]
    public Task CleanInactive() => RunAsync(DataCleanupSection.Accounts, OneYearAgo);

    [Then(@"^""(\w+)"" still exists$")]
    public async Task StillExists(string userName)
    {
        Assert.True(_result!.Succeeded, _result.Problem.ToString());
        Assert.True(await UserExistsAsync(userName));
        Assert.False(await UserExistsAsync("ben"));
    }

    [Given(@"^""(\w+)"" holds ""Book for others"", which the caller lacks, and was last active two years ago$")]
    public async Task MorePermissions(string userName)
    {
        await InactiveAsync(userName, Permissions.BookForOthers);
        await InactiveAsync("ben");
        await UserAsync("caller", Permissions.CleanUpData, Permissions.ManageUsers, Permissions.BookResources);
    }

    [When(@"^the caller cleans up inactive accounts before one year ago$")]
    public Task CallerCleans() => RunAsync(DataCleanupSection.Accounts, OneYearAgo, actor: driver.Principal("caller"));

    // --- Bookings ---

    [Given(@"^a booking of ""(\w+)"" with note ""([^""]+)"" that ended two years ago$")]
    public async Task OldBooking(string userName, string note)
    {
        var id = await PastBookingAsync(userName, TwoYears, note);
        // A change by staff adds a history entry.
        await driver.CreateUserAsync("assistant", [Permissions.BookForOthers, Permissions.ViewBookings], act: false);
        var current = (await BookingAsync(id)).Booking;
        var request = new BookingRequest(current.UserId!, current.Start, current.End, driver.Resource("Laser cutter"), [], note + ", white");
        await driver.Server.AtAsync(driver.Day(TwoYears - 1, 9), async () =>
            Assert.True((await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal("assistant"), id, current.ChangedAt, request))).Succeeded));
        Assert.NotEmpty((await BookingAsync(id)).History);
    }

    [When(@"^bookings before one year ago are (anonymized|deleted)$")]
    public Task CleanBookings(string mode) =>
        RunAsync(DataCleanupSection.Bookings, OneYearAgo, mode == "anonymized" ? DataCleanupMode.Anonymize : DataCleanupMode.Delete);

    [Then(@"^the booking still exists with its resource and interval, shows ""deleted user"", and has no note, attribute values or history$")]
    public async Task Anonymized()
    {
        Assert.True(_result!.Succeeded);
        var details = await BookingAsync(_bookings.Single());
        var booking = details.Booking;
        Assert.Equal(("Laser cutter", driver.Day(TwoYears, 13), driver.Day(TwoYears, 14)), (booking.ResourceName, booking.Start, booking.End));
        Assert.Null(details.User);
        Assert.Null(booking.Note);
        Assert.Empty(booking.Attributes);
        Assert.Empty(details.History);
        Assert.True(await UserExistsAsync("jdoe"));
    }

    [Given(@"^a booking that ended last week$")]
    public Task LastWeek() => PastBookingAsync("jdoe", -7);

    [Then(@"^the booking still exists$")]
    public async Task BookingExists()
    {
        Assert.Equal(new DataCleanupResult(0), _result);
        Assert.Equal("jdoe", (await BookingAsync(_bookings.Single())).User?.UserName);
    }

    // --- Events ---

    private async Task<int> OldEventAsync(EventRegistrationInput? registration = null, IReadOnlyList<EventResourceInput>? resources = null)
    {
        await driver.CreateUserAsync("assistant", [Permissions.ManageEvents, Permissions.BookResources], act: false);
        var start = driver.Day(TwoYears, 13);
        return (_event = await driver.CreateEventAsync(new EventInput("Laser cutter introduction", null, start, start.AddHours(1), null, null,
            driver.User("assistant").Id, resources ?? [], registration ?? new EventRegistrationInput(false)))).Value;
    }

    [Given(@"^an event that ended two years ago with a completed registration of ""(\w+)""$")]
    public async Task OldEventWithRegistration(string userName)
    {
        var id = await OldEventAsync(new EventRegistrationInput(true, Questions: [new EventQuestionInput("Experience", BookingAttributeType.Text, false, 200)]));
        await UserAsync(userName);
        var start = driver.Day(TwoYears, 13);
        await driver.Server.AtAsync(start.AddDays(-1), async () =>
            Assert.True((await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
                s.RegisterAsync(driver.Principal(userName), id, new Dictionary<string, string?> { ["q1"] = "Some" }, false))).Succeeded));
        var registration = (await PageAsync()).Participants.Single().RegistrationId;
        await driver.Server.AtAsync(start.AddMinutes(30), async () =>
            Assert.True((await driver.WithAsync<EventRegistrationService, RegistrationResult>(s =>
                s.SetCompletedAsync(driver.Principal("assistant"), registration, true))).Succeeded));
    }

    private async Task<EventPageInfo> PageAsync() =>
        (await driver.WithAsync<EventRegistrationService, EventPageInfo?>(async s => await s.GetPageAsync(await driver.AdministratorAsync(), _event!.Value)))!;

    [When(@"^events before one year ago are anonymized$")]
    public Task CleanEvents() => RunAsync(DataCleanupSection.Events, OneYearAgo, DataCleanupMode.Anonymize);

    [Then(@"^the event shows one completed registration of ""deleted user"" without answers$")]
    public async Task RegistrationAnonymized()
    {
        Assert.True(_result!.Succeeded);
        var participant = Assert.Single((await PageAsync()).Participants);
        Assert.Null(participant.User);
        Assert.NotNull(participant.CompletedAt);
        Assert.Empty(participant.Answers);
    }

    [Given(@"^an event that ended two years ago uses ""([^""]+)"" with responsible ""(\w+)""$")]
    public async Task OldEventUses(string resource, string responsible)
    {
        var id = await driver.CreateResourceAsync(resource);
        await OldEventAsync(resources: [new EventResourceInput(id, EventResourceMode.Use, null)]);
    }

    [Then(@"^the event's booking of ""([^""]+)"" remains and shows ""deleted user""$")]
    public async Task EventBookingAnonymized(string resource)
    {
        Assert.True(_result!.Succeeded);
        await using var db = await driver.DbAsync();
        var booking = await db.Bookings.SingleAsync(b => b.EventId == _event);
        Assert.Equal(resource, booking.ResourceName);
        Assert.Null((await BookingAsync(booking.Id)).User);
        Assert.True(await UserExistsAsync("assistant"));
    }

    // --- Blocked times and event log ---

    [Given(@"^a block that ended two years ago$")]
    public async Task OldBlockedTime()
    {
        await driver.CreateResourceAsync("Laser cutter");
        _blocked = await driver.CreateBlockedTimeAsync(["Laser cutter"], driver.Day(TwoYears, 8), driver.Day(TwoYears, 18), "Out of order");
        await driver.CreateBlockedTimeAsync(["Laser cutter"], driver.Day(-7, 8), driver.Day(-7, 18), "Maintenance");
    }

    [When(@"^blocks before one year ago are cleaned up$")]
    public Task CleanBlocked() => RunAsync(DataCleanupSection.BlockedTimes, OneYearAgo);

    [Then(@"^the block no longer exists$")]
    public async Task BlockedGone()
    {
        Assert.Equal(new DataCleanupResult(1), _result);
        await using var db = await driver.DbAsync();
        Assert.Equal(["Maintenance"], await db.BlockedTimes.Select(b => b.Reason).ToListAsync());
    }

    [Given(@"^event log entries from (\d+) and (\d+) days ago$")]
    public async Task LogEntries(int recent, int old)
    {
        foreach (var days in new[] { recent, old })
        {
            await driver.RecordEventAsync(driver.Day(-days, 9), new EventRecord(EventLevel.Information, EventCategory.System, $"Marker{days}"));
        }
    }

    [When(@"^entries before (\d+) days ago are cleaned up$")]
    public Task CleanLog(int days) => RunAsync(DataCleanupSection.EventLog, Today.AddDays(-days));

    [Then(@"^only the entry from (\d+) days ago remains$")]
    public async Task OnlyRecent(int days)
    {
        Assert.True(_result!.Succeeded);
        Assert.Equal([$"Marker{days}"], (await service.EventEntriesAsync()).Where(e => e.Type.StartsWith("Marker", StringComparison.Ordinal)).Select(e => e.Type));
    }

    [When(@"^an administrator deletes (\d+) blocks before (\d{4}-\d\d-\d\d)$")]
    public async Task DeletesBlocked(int count, DateOnly cutoff)
    {
        await driver.CreateResourceAsync("Laser cutter");
        var start = cutoff.AddDays(-14).ToDateTime(new TimeOnly(8, 0));
        for (var i = 0; i < count; i++)
        {
            await driver.CreateBlockedTimeAsync(["Laser cutter"], start.AddDays(i), start.AddDays(i).AddHours(10), "Out of order");
        }

        await RunAsync(DataCleanupSection.BlockedTimes, cutoff);
    }

    [Then(@"^the event log contains ""data cleaned up"" naming the administrator, blocks, (\d{4}-\d\d-\d\d) and (\d+)$")]
    public async Task CleanupLogged(string cutoff, string count)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.System.DataCleanedUp);
        Assert.Equal(SlotterDriver.AdminName, entry.ActorName);
        Assert.Equal(nameof(DataCleanupSection.BlockedTimes), entry.Details[EventDetailKeys.Section]);
        Assert.Equal((cutoff, count), (entry.Details[EventDetailKeys.Cutoff], entry.Details[EventDetailKeys.Count]));
    }

    // --- Material sales ---

    [Given(@"^a material sale to ""(\w+)"" from two years ago$")]
    public Task OldMaterialSale(string buyer) => driver.Server.AtAsync(driver.Day(TwoYears, 13), async () =>
    {
        await materials.CreateAsync("Acrylic glass 3 mm", 20);
        Assert.True((await materials.SellAsync(MaterialData.Seller, [("Acrylic glass 3 mm", 2)], buyer)).Succeeded);
    });

    [When(@"^material sales before one year ago are (anonymized|deleted)$")]
    public async Task CleanMaterialSales(string mode)
    {
        await RunAsync(DataCleanupSection.MaterialSales, OneYearAgo, mode == "anonymized" ? DataCleanupMode.Anonymize : DataCleanupMode.Delete);
        Assert.Equal(new DataCleanupResult(1), _result);
    }

    [Then(@"^the sale still exists with its total and without buyer and seller$")]
    public async Task MaterialSaleAnonymized()
    {
        var sale = Assert.Single((await materials.SalesAsync()).Items).Sale;
        Assert.Equal((17.00m, null, null), (sale.Total, sale.BuyerId, sale.SoldById));
    }

    [Then(@"^the sale no longer exists and the stock is unchanged$")]
    public async Task MaterialSaleDeleted()
    {
        Assert.Empty((await materials.SalesAsync()).Items);
        Assert.Equal(18m, (await materials.FindAsync("Acrylic glass 3 mm"))!.Stock);
    }
}
