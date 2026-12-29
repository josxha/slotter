using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Email;
using Slotter.Events;
using Slotter.Users;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Booking rules through <see cref="BookingService"/>. Users the scenario names but does not arrange hold "Book resources"; resources
/// are open Monday–Friday 12:00–18:00 with 30-minute slots. "Monday" is today; times without a day are on Monday.
/// </summary>
[Binding]
[Scope(Feature = "bookings")]
public sealed class BookingsSteps(SlotterDriver driver, ServiceSteps service, ScenarioContext scenario)
{
    private string? _resource;
    private int? _booking;
    private BookingResult? _result;
    private readonly List<BookingResult> _results = [];

    // --- Arrange ---

    private async Task UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }
    }

    private async Task ResourceAsync(string name, Action<Resource>? configure = null)
    {
        await driver.CreateResourceAsync(name, configure: configure);
        _resource = name;
    }

    private async Task<int> ValueIdAsync(string option, string value)
    {
        await using var db = await driver.DbAsync();
        return await db.ResourceOptionValues.Where(v => v.Name == value && db.ResourceOptions.Any(o => o.Id == v.OptionId && o.Name == option)).Select(v => v.Id).SingleAsync();
    }

    /// <summary>Resource <paramref name="resource"/> with option <paramref name="option"/> and the value <paramref name="value"/> (+0.50 per hour).</summary>
    private async Task ResourceWithValueAsync(string resource, string option, string value, decimal price = 0.5m, decimal resourcePrice = 5m)
    {
        var optionId = await driver.OptionAsync(option, new ResourceOptionValue { Name = value, Price = price, PriceMode = PriceMode.Adds },
            new ResourceOptionValue { Name = "PETG", Price = 1m, PriceMode = PriceMode.Adds });
        await ResourceAsync(resource, r =>
        {
            r.Price = resourcePrice;
            r.Options = [new ResourceOptionAssignment { OptionId = optionId }];
        });
    }

    private async Task<BookingResult> BookAsync(string userName, (string Resource, string? Value) item, DateTime start, DateTime end,
        string? note = null, string? actor = null)
    {
        await UserAsync(userName);
        var values = item.Value is null ? new List<int>() : [await ValueIdAsync("Material", item.Value)];
        var request = new BookingRequest(driver.User(userName).Id, start, end, driver.Resource(item.Resource), values, note);
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(actor ?? userName), request));
        _result = result;
        _results.Add(result);
        if (result.Succeeded)
        {
            _booking = result.Id;
        }

        return result;
    }

    private Task<BookingResult> BookAsync(string userName, string resource, DateTime start, DateTime end) =>
        BookAsync(userName, (resource, null), start, end);

    private async Task<BookingDetails> DetailsAsync(int id) =>
        await driver.WithAsync<BookingService, BookingDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id))
        ?? throw new InvalidOperationException($"Booking {id} not found.");

    private async Task<Booking?> FindAsync(int id)
    {
        await using var db = await driver.DbAsync();
        return await db.Bookings.Include(b => b.Values).AsNoTracking().SingleOrDefaultAsync(b => b.Id == id);
    }

    private void ExpectRejected(params string[] messages)
    {
        Assert.NotNull(_result);
        Assert.False(_result.Succeeded, "The booking was saved.");
        foreach (var message in messages)
        {
            service.AssertReported(_result.Problems, message);
        }
    }

    // --- Booking content ---

    [When(@"^""(\w+)"" books ""([^""]+)"" and then ""([^""]+)"" for Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BooksOneAfterTheOther(string userName, string first, string second, string start, string end)
    {
        await ResourceAsync(first);
        await ResourceAsync(second);
        _sameTime = ([first, second], service.At(start), service.At(end));
        await BookAsync(userName, first, service.At(start), service.At(end));
        await BookAsync(userName, second, service.At(start), service.At(end));
    }

    private (string[] Resources, DateTime Start, DateTime End) _sameTime;

    [Then(@"^two bookings exist for ""(\w+)"", each with one resource$")]
    public async Task TwoBookings(string userName)
    {
        Assert.All(_results, r => Assert.True(r.Succeeded, string.Join(", ", service.Texts(r.Problems))));
        await using var db = await driver.DbAsync();
        var id = driver.User(userName).Id;
        var bookings = await db.Bookings.Where(b => b.UserId == id).OrderBy(b => b.Id)
            .Select(b => new { b.ResourceName, b.Start, b.End }).ToListAsync();
        Assert.Equal(_sameTime.Resources, bookings.Select(b => b.ResourceName));
        Assert.All(bookings, b => Assert.Equal((_sameTime.Start, _sameTime.End), (b.Start, b.End)));
    }

    [When(@"^a booking is saved with a note of (\d+) characters$")]
    public async Task NoteOfLength(int length)
    {
        await ResourceAsync("Prusa MK4");
        await BookAsync("jdoe", ("Prusa MK4", null), service.At("13:00"), service.At("14:00"), note: new string('x', length));
    }

    [Then(@"^the booking is rejected with a message at the note$")]
    public void RejectedAtNote()
    {
        ExpectRejected();
        Assert.Contains(_result!.Problems, p => p.Field == BookingFields.Note);
    }

    // --- Rules ---

    [Given(@"^""(\w+)"" has no access to ""([^""]+)""$")]
    public async Task NoAccess(string userName, string resource)
    {
        await UserAsync(userName);
        await driver.CreateResourceAsync(resource, accessFor: []);
    }

    [Then(@"^no booking is saved and ""([^""]+)"" is reported$")]
    public async Task NothingSaved(string message)
    {
        ExpectRejected(message);
        await using var db = await driver.DbAsync();
        Assert.Equal(0, await db.Bookings.CountAsync());
    }

    // --- Start not in the past ---

    [Given(@"^""([^""]+)"" has (\d+)-minute slots and it is Monday (\d\d:\d\d)$")]
    public async Task SlotsAndTime(string resource, int minutes, string time)
    {
        await ResourceAsync(resource, r => r.SlotMinutes = minutes);
        driver.Server.SetLocal(service.At(time));
    }

    [When(@"^""(\w+)"" books Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BooksMonday(string userName, string start, string end) =>
        await BookAsync(userName, _resource!, service.At(start), service.At(end));

    [Then(@"^the booking is rejected with ""([^""]+)""$")]
    public void RejectedWith(string message) => ExpectRejected(message);

    [Then(@"^the booking is rejected$")]
    public void Rejected() => ExpectRejected();

    [Then(@"^the booking is saved$")]
    public void Saved() => Assert.True(_result!.Succeeded, string.Join(", ", service.Texts(_result.Problems)));

    // --- Instances ---

    [Given(@"^""([^""]+)"" with (\d+) instances? is booked Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedMonday(string resource, int instances, string start, string end)
    {
        await ResourceAsync(resource, r => r.Instances = instances);
        await UserAsync("jdoe");
        _booking = await driver.BookAsync("jdoe", resource, service.At(start), service.At(end));
    }

    [Given(@"^""([^""]+)"" with (\d+) instances is booked once Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task BookedOnce(string resource, int instances, string start, string end) => BookedMonday(resource, instances, start, end);

    [Given(@"^""([^""]+)"" with (\d+) instances is booked (\d\d:\d\d)–(\d\d:\d\d) and (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedTwice(string resource, int instances, string start, string end, string start2, string end2)
    {
        await BookedMonday(resource, instances, start, end);
        await UserAsync("ben");
        await driver.BookAsync("ben", resource, service.At(start2), service.At(end2));
    }

    /// <summary>The booking the scenario before arranged; scenarios run on their own, so it is arranged again.</summary>
    [Given(@"^the same booking$")]
    public async Task SameBooking()
    {
        switch (scenario.ScenarioInfo.Title)
        {
            case "Adjacent booking":
                await BookedMonday("Laser cutter", 1, "13:00", "14:00");
                break;
            case "Price changed later":
                await PriceWithValue("Prusa MK4", 1m, "PLA", 0.5m);
                await BooksWithValue("jdoe", "PLA", 90);
                break;
            case "Delete bookings":
                await BookingTomorrow("ben", "Laser cutter");
                break;
            case "Deadline passed":
                await DeadlineAndBooking("Laser cutter", 1440, "jdoe", "Wednesday", "13:00");
                break;
            default:
                throw new InvalidOperationException($"No previous booking for \"{scenario.ScenarioInfo.Title}\".");
        }
    }

    // --- Buffers and overrides ---

    private async Task BufferedAsync(string resource, int instances, int before, int after, string start, string end)
    {
        await ResourceAsync(resource, r => (r.Instances, r.BufferBeforeMinutes, r.BufferAfterMinutes) = (instances, before, after));
        await UserAsync("jdoe");
        _booking = await driver.BookAsync("jdoe", resource, service.At(start), service.At(end));
    }

    [Given(@"^""([^""]+)"" with (\d+) instances?, buffer after (\d+), is booked (?:once )?Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task BufferAfterBooked(string resource, int instances, int after, string start, string end) =>
        BufferedAsync(resource, instances, 0, after, start, end);

    [Given(@"^""([^""]+)"" with (\d+) instances?, buffer before (\d+) and buffer after (\d+), is booked Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task BuffersBooked(string resource, int instances, int before, int after, string start, string end) =>
        BufferedAsync(resource, instances, before, after, start, end);

    [Given(@"^""([^""]+)"" with 1 instance, buffer after (\d+), is booked Monday (\d\d:\d\d)–(\d\d:\d\d); ""(\w+)"" holds ""Book resources"" and ""Ignore buffer times""$")]
    public async Task BufferBookedAndOverride(string resource, int after, string start, string end, string userName)
    {
        await BufferedAsync(resource, 1, 0, after, start, end);
        await driver.CreateUserAsync(userName, [Permissions.BookResources, Permissions.IgnoreBufferTimes], act: false);
    }

    /// <summary>The booking of "Booking into a buffer"; scenarios run on their own, so it is arranged again.</summary>
    [Given(@"^the same booking and ""(\w+)"" holds ""Ignore buffer times""$")]
    public Task SameBufferBooking(string userName) => BufferBookedAndOverride("Laser cutter", 30, "13:00", "14:00", userName);

    [Given(@"^""([^""]+)"" with minimum duration (\d+); ""(\w+)"" holds ""Book resources"" and ""Ignore minimum duration""$")]
    public async Task MinimumAndOverride(string resource, int minimum, string userName)
    {
        await ResourceAsync(resource, r => r.MinDurationMinutes = minimum);
        await driver.CreateUserAsync(userName, [Permissions.BookResources, Permissions.IgnoreMinimumDuration], act: false);
    }

    [Then(@"^the booking is saved with the warning ""shorter than the minimum duration""$")]
    public void SavedWithMinimumWarning()
    {
        Saved();
        Assert.Contains(_result!.Warnings, w => w is { Code: BookingProblemCode.ResourceRule, Issue.Violation: BookingViolation.ShorterThanMinimum });
    }

    [Then(@"^the booking is saved with a warning naming the buffer$")]
    public void SavedWithBufferWarning()
    {
        Saved();
        Assert.Contains(_result!.Warnings, w => w is { Code: BookingProblemCode.BufferConflict, Until: not null });
    }

    [When(@"^""(\w+)"" books it Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BooksItMonday(string userName, string start, string end) => await BookAsync(userName, _resource!, service.At(start), service.At(end));

    [When(@"^""(\w+)"" books it (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task BooksIt(string userName, string start, string end) => BooksItMonday(userName, start, end);

    [When(@"^""(\w+)"" books ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BooksResourceMonday(string userName, string resource, string start, string end)
    {
        await ResourceAsync(resource);
        await BookAsync(userName, resource, service.At(start), service.At(end));
    }

    [Given(@"^""([^""]+)"" with (\d+) instances is booked (\d\d:\d\d)–(\d\d:\d\d) and (\d+) instance is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task BookedAndBlocked(string resource, int instances, string start, string end, int blocked, string blockStart, string blockEnd,
        string reason)
    {
        await BookedMonday(resource, instances, start, end);
        await driver.CreateBlockedTimeAsync([resource], service.At(blockStart), service.At(blockEnd), reason, blocked);
    }

    [Given(@"^""([^""]+)"" with (\d+) instance is free Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task FreeMonday(string resource, int instances, string start, string end)
    {
        await ResourceAsync(resource, r => r.Instances = instances);
        (_start, _end) = (service.At(start), service.At(end));
    }

    private DateTime _start;
    private DateTime _end;

    [When(@"^""(\w+)"" and ""(\w+)"" save a booking for that interval at the same time$")]
    public async Task SaveConcurrently(string first, string second)
    {
        await UserAsync(first);
        await UserAsync(second);
        await Task.WhenAll(BookAsync(first, _resource!, _start, _end), BookAsync(second, _resource!, _start, _end));
    }

    [Then(@"^exactly one booking is saved and the other request reports the conflict$")]
    public void ExactlyOne()
    {
        Assert.Single(_results, r => r.Succeeded);
        var failed = Assert.Single(_results, r => !r.Succeeded);
        Assert.Contains(failed.Problems, p => p.Code == BookingProblemCode.Conflict);
    }

    // --- Price ---

    [Given(@"^""([^""]+)"" with price (\d+\.\d\d) and ""(\w+)"" (\d+\.\d\d) \(adds\)$")]
    public async Task PriceWithValue(string resource, decimal price, string value, decimal valuePrice) =>
        await ResourceWithValueAsync(resource, "Material", value, valuePrice, price);

    [When(@"^""(\w+)"" books it with ""(\w+)"" for (\d+) minutes$")]
    public async Task BooksWithValue(string userName, string value, int minutes) =>
        await BookAsync(userName, (_resource!, value), service.At("13:00"), service.At("13:00").AddMinutes(minutes));

    [Then(@"^the booking shows (\d+\.\d\d) per hour and (\d+\.\d\d) in total$")]
    public async Task ShowsPrice(decimal perHour, decimal total)
    {
        Saved();
        var booking = (await DetailsAsync(_booking!.Value)).Booking;
        Assert.Equal(perHour, booking.PricePerHour);
        Assert.Equal(total, booking.Total);
    }

    /// <summary>Resource with a price per day whose bookings may end after closing, so that they can last several days.</summary>
    private async Task DayPriceResourceAsync(string resource, decimal price, IReadOnlyList<ResourceOptionValue>? values = null)
    {
        int? optionId = values is { Count: > 0 } ? await driver.OptionAsync("Material", [.. values]) : null;
        await ResourceAsync(resource, r =>
        {
            (r.Price, r.PriceUnit, r.EndRule) = (price, PriceUnit.Day, EndRule.EndMayExceed);
            if (optionId is { } id)
            {
                r.Options = [new ResourceOptionAssignment { OptionId = id }];
            }
        });
    }

    [Given(@"^""([^""]+)"" with price (\d+\.\d\d) per day$")]
    public Task WithDayPrice(string resource, decimal price) => DayPriceResourceAsync(resource, price);

    [Given(@"^""([^""]+)"" with price (\d+\.\d\d) per week$")]
    public Task WithWeekPrice(string resource, decimal price) =>
        ResourceAsync(resource, r => (r.Price, r.PriceUnit, r.EndRule) = (price, PriceUnit.Week, EndRule.EndMayExceed));

    [When(@"^""(\w+)"" books it for (\d+) days$")]
    public async Task BooksForDays(string userName, int days) =>
        await BookAsync(userName, _resource!, service.At("13:00"), service.At("13:00", days));

    [Then(@"^the booking shows (\d+\.\d\d) per week and (\d+\.\d\d) in total$")]
    public async Task ShowsWeekPrice(decimal perWeek, decimal total)
    {
        Saved();
        var booking = (await DetailsAsync(_booking!.Value)).Booking;
        Assert.Equal((perWeek, total), (booking.PricePerWeek, booking.Total));
    }

    [Given(@"^""([^""]+)"" with price (\d+\.\d\d) per day and ""(\w+)"" (\d+\.\d\d) per hour \(adds\)$")]
    public Task WithDayPriceAndValue(string resource, decimal price, string value, decimal valuePrice) =>
        DayPriceResourceAsync(resource, price, [new ResourceOptionValue { Name = value, Price = valuePrice, PriceUnit = PriceUnit.Hour }]);

    [Given(@"^""(\w+)"" booked ""([^""]+)"" with price (\d+\.\d\d) per day for (\d+) hours$")]
    public async Task BookedWithDayPrice(string userName, string resource, decimal price, int hours)
    {
        await WithDayPrice(resource, price);
        await BooksForHours(userName, hours);
        Saved();
    }

    [When(@"^""(\w+)"" books it for (\d+) hours$")]
    public async Task BooksForHours(string userName, int hours) =>
        await BookAsync(userName, _resource!, service.At("13:00"), service.At("13:00").AddHours(hours));

    [When(@"^""(\w+)"" books it with ""(\w+)"" for (\d+) hours$")]
    public async Task BooksWithValueForHours(string userName, string value, int hours) =>
        await BookAsync(userName, (_resource!, value), service.At("13:00"), service.At("13:00").AddHours(hours));

    [Then(@"^the booking shows (\d+\.\d\d) per day and (\d+\.\d\d) in total$")]
    public Task ShowsDayPrice(decimal perDay, decimal total) => ShowsPrices(0m, perDay, total);

    [Then(@"^the booking shows (\d+\.\d\d) per hour, (\d+\.\d\d) per day and (\d+\.\d\d) in total$")]
    public async Task ShowsPrices(decimal perHour, decimal perDay, decimal total)
    {
        Saved();
        var booking = (await DetailsAsync(_booking!.Value)).Booking;
        Assert.Equal((perHour, perDay, total), (booking.PricePerHour, booking.PricePerDay, booking.Total));
    }

    [When(@"^an administrator changes the price of ""([^""]+)"" to (\d+\.\d\d) per (hour|day)$")]
    public async Task ChangeResourcePrice(string resource, decimal price, string unit)
    {
        var admin = await driver.AdministratorAsync();
        var loaded = (await driver.WithAsync<ResourceService, Resource?>(s => s.GetAsync(driver.Resource(resource))))!;
        (loaded.Price, loaded.PriceUnit) = (price, Patterns.PriceUnit(unit));
        var result = await driver.WithAsync<ResourceService, ResourceResult>(s => s.SaveAsync(admin, loaded));
        Assert.True(result.Succeeded);
    }

    [When(@"^an administrator changes the price of ""(\w+)"" to (\d+\.\d\d)$")]
    public async Task ChangeValuePrice(string value, decimal price)
    {
        var admin = await driver.AdministratorAsync();
        await using var db = await driver.DbAsync();
        var option = await db.ResourceOptions.Include(o => o.Values).AsNoTracking().SingleAsync(o => o.Values.Any(v => v.Name == value));
        option.Values.Single(v => v.Name == value).Price = price;
        var result = await driver.WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(admin, option));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the booking still shows (\d+\.\d\d)$")]
    public async Task StillShows(decimal total) => Assert.Equal(total, (await DetailsAsync(_booking!.Value)).Booking.Total);

    // --- Event log ---

    [Then(@"^the event log contains an entry naming ""(\w+)"", ""([^""]+)"" and the interval$")]
    public async Task LogNamesBooking(string userName, string resource)
    {
        Saved();
        var log = await service.EventLogAsync();
        Assert.Contains(log, e => e.Contains(userName) && e.Contains(resource) && e.Contains("2030-01-14 13:00") && e.Contains("14:00"));
    }

    // --- Deleting resources, values and accounts ---

    private int? _other;

    [Given(@"^upcoming bookings of ""(\w+)"" for ""([^""]+)"" and for ""([^""]+)"" at the same time$")]
    public async Task UpcomingTwo(string userName, string first, string second)
    {
        await ResourceAsync(first);
        await ResourceAsync(second);
        await UserAsync(userName);
        _other = await driver.BookAsync(userName, first, service.At("13:00"), service.At("14:00"));
        _booking = await driver.BookAsync(userName, second, service.At("13:00"), service.At("14:00"));
    }

    [Given(@"^a booking of ""(\w+)"" with ""([^""]+)""$")]
    public async Task BookingWith(string userName, string resource)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, resource, service.At("13:00"), service.At("14:00"));
    }

    [Given(@"^an upcoming booking of ""(\w+)"" with ""([^""]+)"" only$")]
    public async Task UpcomingOne(string userName, string resource)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, resource, service.At("13:00"), service.At("14:00"));
    }

    [When(@"^""([^""]+)"" is deleted$")]
    public async Task ResourceDeleted(string resource)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<EventService, ResourceResult>(s => s.DeleteResourceAsync(admin, driver.Resource(resource)));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the booking of ""([^""]+)"" still exists and ""(\w+)"" gets the cancellation email for ""([^""]+)""$")]
    public async Task OtherStays(string kept, string userName, string deleted)
    {
        Assert.Equal(kept, (await FindAsync(_other!.Value))!.ResourceName);
        Assert.Null(await FindAsync(_booking!.Value));
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.Type == EmailTypes.BookingCancelled);
        Assert.Equal(driver.User(userName).Email, mail.To.Address);
        Assert.Contains(deleted, mail.TextBody);
    }

    [Then(@"^the booking and its history no longer exist$")]
    public async Task GoneWithHistory()
    {
        Assert.Null(await FindAsync(_booking!.Value));
        await using var db = await driver.DbAsync();
        Assert.False(await db.BookingChanges.AnyAsync(c => c.BookingId == _booking!.Value));
    }

    [Then(@"^the booking no longer exists and ""(\w+)"" gets the cancellation email$")]
    public async Task GoneWithEmail(string userName)
    {
        var booking = await FindAsync(_booking!.Value);
        Assert.True(booking is null || booking.CancelledAt is not null, "The booking still exists.");
        Assert.Contains(driver.Server.Emails.Sent, m => m.Type == EmailTypes.BookingCancelled && m.To.Address == driver.User(userName).Email);
    }

    [Given(@"^a booking with ""Material: (\w+)""$")]
    public async Task BookingWithValue(string value)
    {
        await ResourceWithValueAsync("Prusa MK4", "Material", "PLA");
        await BookAsync("jdoe", ("Prusa MK4", value), service.At("13:00"), service.At("14:00"));
        Saved();
    }

    [When(@"^the value ""(\w+)"" is removed from ""(\w+)""$")]
    public async Task ValueRemoved(string value, string option)
    {
        var admin = await driver.AdministratorAsync();
        await using var db = await driver.DbAsync();
        var entity = await db.ResourceOptions.Include(o => o.Values).AsNoTracking().SingleAsync(o => o.Name == option);
        entity.Values.RemoveAll(v => v.Name == value);
        var result = await driver.WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(admin, entity));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
    }

    [Then(@"^the booking still shows ""(\w+)"" with its stored price$")]
    public async Task StillShowsValue(string value)
    {
        var stored = Assert.Single((await DetailsAsync(_booking!.Value)).Booking.Values);
        Assert.Equal(value, stored.ValueName);
        Assert.Equal(1m, stored.Price);
    }

    [Given(@"^""(\w+)"" has a past booking for ""([^""]+)"" with note ""([^""]+)""$")]
    public async Task PastBooking(string userName, string resource, string note)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, resource, service.At("13:00", -7), service.At("14:00", -7), note: note);
    }

    [Given(@"^""(\w+)"" has a booking for ""([^""]+)"" tomorrow$")]
    public async Task BookingTomorrow(string userName, string resource)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, resource, service.At("13:00", 1), service.At("14:00", 1));
    }

    [When(@"^an administrator deletes ""(\w+)"" and (keeps|deletes) owned data$")]
    public async Task DeleteUser(string userName, string mode)
    {
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, mode == "deletes"));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the booking still exists for ""([^""]+)"", shows ""deleted user"" and has no note and no history$")]
    public async Task KeptAnonymized(string resource)
    {
        var details = await DetailsAsync(_booking!.Value);
        Assert.Equal(resource, details.Booking.ResourceName);
        Assert.Null(details.User);
        Assert.Null(details.Booking.Note);
        Assert.Empty(details.History);
    }

    [Then(@"^the booking no longer exists and ""([^""]+)"" is free$")]
    public async Task GoneAndFree(string resource)
    {
        Assert.Null(await FindAsync(_booking!.Value));
        await BookAsync("anna", resource, service.At("13:00", 1), service.At("14:00", 1));
        Saved();
    }

    [Then(@"^the booking no longer exists$")]
    public async Task Gone() => Assert.Null(await FindAsync(_booking!.Value));

    // --- Cancellation ---

    /// <summary>
    /// Staff in the cancel and change scenarios: "Book for others" plus "View bookings", without which the service reports
    /// "not found" (scenario "Staff without view permission").
    /// </summary>
    private static readonly string[] StaffPermissions = [Permissions.BookForOthers, Permissions.ViewBookings];

    private BookingResult? _cancel;

    private async Task CancelAsync(string actor, int id) =>
        _cancel = await driver.WithAsync<BookingService, BookingResult>(s => s.CancelAsync(driver.Principal(actor), id));

    private void ExpectCancelRejected(string? message = null)
    {
        Assert.NotNull(_cancel);
        Assert.False(_cancel.Succeeded, "The booking was cancelled.");
        if (message is not null)
        {
            service.AssertReported(_cancel.Problems, message);
        }
    }

    [Given(@"^""([^""]+)"" with 1 instance is booked by ""(\w+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedBy(string resource, string userName, string start, string end)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, resource, service.At(start), service.At(end));
    }

    [When(@"^the booking is cancelled and ""(\w+)"" books Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task CancelledAndBooked(string userName, string start, string end)
    {
        _cancelled = _booking;
        await driver.CancelBookingAsync(_booking!.Value);
        await BookAsync(userName, _resource!, service.At(start), service.At(end));
    }

    private int? _cancelled;

    [Then(@"^the booking of ""(\w+)"" is saved and the booking of ""(\w+)"" shows ""cancelled""$")]
    public async Task SavedAndCancelled(string saved, string cancelled)
    {
        Saved();
        Assert.Equal(driver.User(saved).Id, (await FindAsync(_result!.Id!.Value))!.UserId);
        var old = (await FindAsync(_cancelled!.Value))!;
        Assert.Equal(driver.User(cancelled).Id, old.UserId);
        Assert.NotNull(old.CancelledAt);
    }

    [Given(@"^""([^""]+)"" with cancellation deadline (\d+) minutes and a booking of ""(\w+)"" for (\w+) (\d\d:\d\d)$")]
    public async Task DeadlineAndBooking(string resource, int minutes, string userName, string day, string start)
    {
        await ResourceAsync(resource, r => r.CancellationDeadlineMinutes = minutes);
        await UserAsync(userName);
        var at = service.At(start, ServiceSteps.Offset(day));
        _booking = await driver.BookAsync(userName, resource, at, at.AddHours(1));
    }

    [When(@"^""(\w+)"" cancels it (\w+) (\d\d:\d\d)$")]
    public async Task CancelsAt(string userName, string day, string time)
    {
        driver.Server.SetLocal(service.At(time, ServiceSteps.Offset(day)));
        await CancelAsync(userName, _booking!.Value);
    }

    [Then(@"^the booking is cancelled$")]
    public async Task IsCancelled()
    {
        Assert.True(_cancel!.Succeeded, string.Join(", ", service.Texts(_cancel.Problems)));
        Assert.NotNull((await FindAsync(_booking!.Value))!.CancelledAt);
    }

    [Then(@"^the cancellation is rejected with ""([^""]+)""$")]
    public void CancelRejectedWith(string message) => ExpectCancelRejected(message);

    [Given(@"^""([^""]+)"" has no cancellation deadline$")]
    public async Task NoDeadline(string resource) => await ResourceAsync(resource, r => r.CancellationDeadlineMinutes = null);

    [When(@"^""(\w+)"" cancels a booking of it$")]
    public async Task CancelsBookingOfIt(string userName)
    {
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, _resource!, service.At("13:00", 1), service.At("14:00", 1));
        await CancelAsync(userName, _booking.Value);
    }

    [Given(@"^""(\w+)"" has bookings of ""([^""]+)"" \(deadline (\d+)\) and ""([^""]+)"" \(deadline (\d+)\) at the same time$")]
    public async Task TwoDeadlines(string userName, string first, int firstDeadline, string second, int secondDeadline)
    {
        await ResourceAsync(first, r => r.CancellationDeadlineMinutes = firstDeadline);
        await ResourceAsync(second, r => r.CancellationDeadlineMinutes = secondDeadline);
        await UserAsync(userName);
        _other = await driver.BookAsync(userName, first, service.At("13:00", 1), service.At("14:00", 1));
        _booking = await driver.BookAsync(userName, second, service.At("13:00", 1), service.At("14:00", 1));
    }

    private BookingResult? _otherCancel;

    [When(@"^""(\w+)"" cancels both (\d+) minutes before the start$")]
    public async Task CancelsBothBefore(string userName, int minutes)
    {
        driver.Server.SetLocal(service.At("13:00", 1).AddMinutes(-minutes));
        await CancelAsync(userName, _other!.Value);
        _otherCancel = _cancel;
        await CancelAsync(userName, _booking!.Value);
    }

    [When(@"^""(\w+)"" cancels (\d+) minutes before the start$")]
    public async Task CancelsBefore(string userName, int minutes)
    {
        driver.Server.SetLocal(service.At("13:00", 1).AddMinutes(-minutes));
        await CancelAsync(userName, _booking!.Value);
    }

    [Then(@"^the booking of ""([^""]+)"" is cancelled and the cancellation of ""([^""]+)"" is rejected$")]
    public async Task OneCancelled(string cancelled, string kept)
    {
        Assert.True(_otherCancel!.Succeeded, string.Join(", ", service.Texts(_otherCancel.Problems)));
        var other = (await FindAsync(_other!.Value))!;
        Assert.Equal((cancelled, true), (other.ResourceName, other.IsCancelled));
        ExpectCancelRejected();
        Assert.Contains(_cancel!.Problems, p => p.Code == BookingProblemCode.CancellationDeadlinePassed);
        var booking = (await FindAsync(_booking!.Value))!;
        Assert.Equal((kept, false), (booking.ResourceName, booking.IsCancelled));
    }

    [Given(@"^""(\w+)"" holds ""Book for others"" and ""(\w+)"" has a booking starting in (\d+) minutes$")]
    public async Task StaffAndSoonBooking(string staff, string userName, int minutes)
    {
        await driver.CreateUserAsync(staff, StaffPermissions, act: false);
        await ResourceAsync("Laser cutter");
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, "Laser cutter", service.At("13:00"), service.At("14:00"));
        driver.Server.SetLocal(service.At("13:00").AddMinutes(-minutes));
    }

    [When(@"^""(\w+)"" cancels it$")]
    public async Task CancelsIt(string userName) => await CancelAsync(userName, _booking!.Value);

    // --- Changes ---

    private BookingResult? _change;

    private async Task<BookingResult> ChangeAsync(string actor, int id, Func<Booking, BookingRequest, BookingRequest> change, (DateTime? Value, bool Set) changedAt = default)
    {
        var booking = (await FindAsync(id))!;
        var request = new BookingRequest(booking.UserId!, booking.Start, booking.End, booking.ResourceId!.Value,
            booking.Values.Where(v => v.ValueId is not null).Select(v => v.ValueId!.Value).ToList(), booking.Note);
        var at = changedAt.Set ? changedAt.Value : booking.ChangedAt;
        return _change = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(actor), id, at, change(booking, request)));
    }

    private void ExpectChangeRejected(string message)
    {
        Assert.NotNull(_change);
        Assert.False(_change.Succeeded, "The change was saved.");
        service.AssertReported(_change.Problems, message);
    }

    [Given(@"^""(\w+)"" holds ""Book resources"" and has a booking$")]
    public async Task HoldsAndHasBooking(string userName)
    {
        await UserAsync(userName);
        await ResourceAsync("Laser cutter");
        _booking = await driver.BookAsync(userName, "Laser cutter", service.At("13:00", 1), service.At("14:00", 1));
    }

    [When(@"^""(\w+)"" tries to change it$")]
    public async Task TriesToChange(string userName) => await ChangeAsync(userName, _booking!.Value, (_, r) => r with { Note = "changed" });

    [Then(@"^the change is rejected with ""([^""]+)""$")]
    public void ChangeRejectedWith(string message) => ExpectChangeRejected(message);

    [Given(@"^""(\w+)"" holds ""Book for others""; ""(\w+)"" has ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) and it is Monday (\d\d:\d\d)$")]
    public async Task StaffAndRunningBooking(string staff, string userName, string resource, string start, string end, string now)
    {
        await driver.CreateUserAsync(staff, StaffPermissions, act: false);
        await ResourceAsync(resource);
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, resource, service.At(start), service.At(end));
        driver.Server.SetLocal(service.At(now));
    }

    [Given(@"^""(\w+)"" holds ""Book for others"" and has ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task StaffOwnBooking(string staff, string resource, string start, string end)
    {
        await driver.CreateUserAsync(staff, [Permissions.BookForOthers], act: false);
        await ResourceAsync(resource);
        _booking = await driver.BookAsync(staff, resource, service.At(start), service.At(end));
    }

    [When(@"^""(\w+)"" changes the end to (\d\d:\d\d) and ""([^""]+)"" is free until (\d\d:\d\d)$")]
    public async Task ChangesEnd(string staff, string end, string resource, string until)
    {
        _price = (await FindAsync(_booking!.Value))!.Total;
        await ChangeAsync(staff, _booking!.Value, (_, r) => r with { End = service.At(end) });
    }

    private decimal _price;

    [Then(@"^the booking ends at (\d\d:\d\d) and the price is recomputed$")]
    public async Task EndsAt(string end)
    {
        Assert.True(_change!.Succeeded, string.Join(", ", service.Texts(_change.Problems)));
        var booking = (await FindAsync(_booking!.Value))!;
        Assert.Equal(service.At(end), booking.End);
        Assert.True(booking.Total > _price, $"Price {booking.Total} was not recomputed from {_price}.");
    }

    [Given(@"^""([^""]+)"" with 1 instance is also booked by ""(\w+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task AlsoBooked(string resource, string other, string start, string end)
    {
        await driver.CreateUserAsync("assistant", StaffPermissions, act: false);
        await ResourceAsync(resource);
        await UserAsync("jdoe");
        _booking = await driver.BookAsync("jdoe", resource, service.At("13:00"), service.At("14:00"));
        await UserAsync(other);
        await driver.BookAsync(other, resource, service.At(start), service.At(end));
    }

    [When(@"^""(\w+)"" changes the booking of ""(\w+)"" to Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task ChangesTo(string staff, string userName, string start, string end) =>
        await ChangeAsync(staff, _booking!.Value, (_, r) => r with { Start = service.At(start), End = service.At(end) });

    private DateTime? _opened;

    [Given(@"^""(\w+)"" and an administrator open the booking of ""(\w+)""$")]
    public async Task BothOpen(string staff, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.BookForOthers, Permissions.ViewBookings], act: false);
        await ResourceAsync("Laser cutter");
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, "Laser cutter", service.At("13:00", 1), service.At("14:00", 1));
        _opened = (await FindAsync(_booking.Value))!.ChangedAt;
    }

    [When(@"^the administrator saves a change and then ""(\w+)"" saves a change$")]
    public async Task BothSave(string staff)
    {
        var admin = await driver.AdministratorAsync();
        // The test clock stands still; time passes between opening and saving.
        driver.Server.SetLocal(driver.Day(0, 9).AddMinutes(1));
        var booking = (await FindAsync(_booking!.Value))!;
        var request = new BookingRequest(booking.UserId!, booking.Start, booking.End, booking.ResourceId!.Value, [], "by admin");
        var first = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(admin, booking.Id, _opened, request));
        Assert.True(first.Succeeded);
        await ChangeAsync(staff, _booking.Value, (_, r) => r with { Note = "by staff" }, (_opened, true));
    }

    [Then(@"^the change of ""(\w+)"" is rejected with ""changed in the meantime"" and the administrator's change remains$")]
    public async Task MeanwhileRejected(string staff)
    {
        Assert.False(_change!.Succeeded);
        Assert.Contains(_change.Problems, p => p.Code == BookingProblemCode.ChangedMeanwhile);
        Assert.Equal("by admin", (await FindAsync(_booking!.Value))!.Note);
    }

    [When(@"^""(\w+)"" cancels a booking of ""([^""]+)""$")]
    public async Task CancelsBookingOf(string userName, string resource)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, resource, service.At("13:00", 2), service.At("14:00", 2));
        await CancelAsync(userName, _booking.Value);
        Assert.True(_cancel!.Succeeded, string.Join(", ", service.Texts(_cancel.Problems)));
    }

    [Then(@"^the event log contains ""booking cancelled"" naming ""(\w+)"" and ""([^""]+)""$")]
    public async Task LogCancelled(string userName, string resource) =>
        Assert.Contains(await service.EventLogAsync(), e => e.Contains("cancelled", StringComparison.OrdinalIgnoreCase) && e.Contains(userName) && e.Contains(resource));

    // --- Viewing ---

    private BookingDetails? _shown;
    private bool _opensDone;

    [Given(@"^""(\w+)"" holds ""Book for others"" but not ""View bookings"", and ""(\w+)"" booked for herself$")]
    public async Task StaffWithoutView(string staff, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.BookForOthers], act: false);
        await ResourceAsync("Laser cutter");
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, "Laser cutter", service.At("13:00", 1), service.At("14:00", 1));
    }

    [Given(@"^""(\w+)"" holds ""Book for others"" and booked for ""(\w+)""$")]
    public async Task StaffBookedFor(string staff, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.BookForOthers], act: false);
        await ResourceAsync("Laser cutter");
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, "Laser cutter", service.At("13:00", 1), service.At("14:00", 1), bookedBy: staff);
    }

    [Given(@"^""(\w+)"" holds ""View bookings""$")]
    public async Task HoldsView(string userName)
    {
        await driver.CreateUserAsync(userName, [Permissions.ViewBookings], act: false);
        await ResourceAsync("Laser cutter");
        await UserAsync("anna");
        _booking = await driver.BookAsync("anna", "Laser cutter", service.At("13:00", 1), service.At("14:00", 1));
    }

    [When(@"^""(\w+)"" opens (?:the booking of ""\w+""|that booking|the event's booking)$")]
    public async Task Opens(string userName)
    {
        _shown = await driver.WithAsync<BookingService, BookingDetails?>(s => s.GetAsync(driver.Principal(userName), _booking!.Value));
        _opensDone = true;
    }

    [Then(@"^""not found"" is shown$")]
    public void NotFound()
    {
        Assert.True(_opensDone);
        Assert.Null(_shown);
    }

    [Then(@"^the details are shown$")]
    public void DetailsShown() => Assert.NotNull(_shown);

    // --- Payment status ---

    private BookingResult? _payment;

    /// <summary>A one-hour booking of "Laser cutter" for <paramref name="userName"/> whose total is <paramref name="total"/>.</summary>
    private async Task BookingWithTotalAsync(string userName, decimal total)
    {
        await UserAsync(userName);
        await ResourceAsync("Laser cutter", r => r.Price = total);
        _booking = await driver.BookAsync(userName, "Laser cutter", service.At("13:00", 1), service.At("14:00", 1));
    }

    private async Task<BookingResult> SetPaidAsync(string userName) =>
        _payment = await driver.WithAsync<BookingService, BookingResult>(s => s.SetPaidAsync(driver.Principal(userName), _booking!.Value, true));

    [Given(@"^""(\w+)"" has a booking of ""Laser cutter"" with total (\d+\.\d\d)$")]
    public Task HasBookingWithTotal(string userName, decimal total) => BookingWithTotalAsync(userName, total);

    [Given(@"^""(\w+)"" holds ""Book resources"" and has a booking with total (\d+\.\d\d)$")]
    public Task HoldsAndHasBookingWithTotal(string userName, decimal total) => BookingWithTotalAsync(userName, total);

    [Given(@"^a booking with total (\d+\.\d\d)$")]
    public Task BookingWithTotal(decimal total) => BookingWithTotalAsync("jdoe", total);

    /// <summary>Staff also hold "View bookings": without it, bookings of others are not found (as for changing and cancelling).</summary>
    [When(@"^""(\w+)"" holds ""Book for others"" and marks it as paid$")]
    public async Task MarksPaid(string userName)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookForOthers, Permissions.ViewBookings], act: false);
        await SetPaidAsync(userName);
    }

    [When(@"^""(\w+)"" tries to mark it as paid$")]
    public Task TriesToMarkPaid(string userName) => SetPaidAsync(userName);

    [When(@"^""(\w+)"" opens its details page$")]
    public async Task OpensDetails(string userName)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookForOthers, Permissions.ViewBookings], act: false);
        await Opens(userName);
    }

    [Then(@"^the booking shows ""paid"" with the time and ""(\w+)""$")]
    public async Task ShowsPaid(string userName)
    {
        Assert.True(_payment!.Succeeded, string.Join(", ", _payment.Problems));
        var payment = (await DetailsAsync(_booking!.Value)).Payment!;
        Assert.Equal(Slotter.Payments.PaymentStatus.Paid, payment.Status);
        Assert.Equal(driver.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime, payment.At);
        Assert.Equal(userName, payment.By!.UserName);
    }

    [Given(@"^the wallet of ""(\w+)"" has balance (\d+\.\d\d)$")]
    public async Task WalletBalance(string userName, decimal balance)
    {
        await UserAsync(userName);
        await driver.CreditWalletAsync(userName, balance);
    }

    [When(@"^""(\w+)"" books with total (\d+\.\d\d) and uses the wallet balance$")]
    public async Task BooksWithWallet(string userName, decimal total)
    {
        await UserAsync(userName);
        await ResourceAsync("Laser cutter", r => r.Price = total);
        var request = new BookingRequest(driver.User(userName).Id, service.At("13:00", 1), service.At("14:00", 1), driver.Resource("Laser cutter"), [], null,
            UseWallet: true);
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        _booking = result.Id;
    }

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d) and ""(\w+)"" holds ""Book for others""$")]
    public async Task BookingAndStaff(string userName, decimal total, string staff)
    {
        await BookingWithTotalAsync(userName, total);
        await driver.CreateUserAsync(staff, [Permissions.BookForOthers, Permissions.ViewBookings], act: false);
    }

    [Given(@"^""(\w+)"" has a booking with total (\d+\.\d\d) with (\d+\.\d\d) from the wallet$")]
    public async Task BookingPartlyFromWallet(string userName, decimal total, decimal wallet)
    {
        await WalletBalance(userName, wallet);
        await BooksWithWallet(userName, total);
        await driver.CreateUserAsync("assistant", [Permissions.BookForOthers, Permissions.ViewBookings], act: false);
    }

    [When(@"^""(\w+)"" marks it as paid$")]
    public Task MarksPaidPlain(string userName) => MarksPaidWithDetails(userName, null);

    [When(@"^""(\w+)"" marks it as paid with payment details ""([^""]+)""$")]
    public async Task MarksPaidWithDetails(string userName, string? details) =>
        _payment = await driver.WithAsync<BookingService, BookingResult>(s =>
            s.SetPaidAsync(driver.Principal(userName), _booking!.Value, true, details: string.IsNullOrEmpty(details) ? null : details));

    [Then(@"^the booking shows ""paid"" and the payment details ""([^""]+)""$")]
    public async Task ShowsDetails(string details)
    {
        Assert.True(_payment!.Succeeded, string.Join(", ", _payment.Problems));
        var payment = (await DetailsAsync(_booking!.Value)).Payment!;
        Assert.Equal((Slotter.Payments.PaymentStatus.Paid, details), (payment.Status, payment.Details));
    }

    [Then(@"^the booking is ""(paid|not paid)"" with (\d+\.\d\d) from the wallet and (\d+\.\d\d) (manual|open)$")]
    public async Task PaymentParts(string status, decimal wallet, decimal rest, string kind)
    {
        var payment = (await DetailsAsync(_booking!.Value)).Payment!;
        Assert.Equal(status == "paid" ? Slotter.Payments.PaymentStatus.Paid : Slotter.Payments.PaymentStatus.NotPaid, payment.Status);
        Assert.Equal(wallet, payment.Wallet);
        Assert.Equal(rest, kind == "manual" ? payment.Manual : payment.Open);
    }

    [Then(@"^the change is rejected and the booking stays ""not paid""$")]
    public async Task PaymentRejected()
    {
        Assert.False(_payment!.Succeeded, "The payment status was changed.");
        Assert.Equal(Slotter.Payments.PaymentStatus.NotPaid, (await DetailsAsync(_booking!.Value)).Payment!.Status);
    }

    [Then(@"^no payment status is shown$")]
    public void NoPaymentShown()
    {
        Assert.NotNull(_shown);
        Assert.Null(_shown.Payment);
        Assert.False(_shown.CanSetPayment);
    }

    // --- History ---

    [Given(@"^a booking of ""(\w+)"" with note ""([^""]+)""$")]
    public async Task BookingWithNote(string userName, string note)
    {
        await driver.CreateUserAsync("assistant", [Permissions.BookForOthers, Permissions.ViewBookings], act: false);
        await ResourceAsync("Laser cutter");
        await UserAsync(userName);
        _booking = await driver.BookAsync(userName, "Laser cutter", service.At("13:00", 1), service.At("14:00", 1), note: note);
    }

    [When(@"^""(\w+)"" changes the note to ""([^""]+)""$")]
    public async Task ChangesNote(string staff, string note)
    {
        await ChangeAsync(staff, _booking!.Value, (_, r) => r with { Note = note });
        Assert.True(_change!.Succeeded, string.Join(", ", service.Texts(_change.Problems)));
    }

    [Then(@"^the booking has a history entry ""changed"" by ""(\w+)"" with field note, old value ""([^""]+)"" and new value ""([^""]+)""$")]
    public async Task NoteHistory(string actor, string before, string after)
    {
        var entry = (await DetailsAsync(_booking!.Value)).History.Single(h => h.Kind == BookingChangeKind.Changed);
        Assert.Equal(actor, entry.Actor!.UserName);
        var field = Assert.Single(entry.Fields);
        Assert.Equal(BookingFields.Note, field.Field);
        Assert.Equal([before], field.Before);
        Assert.Equal([after], field.After);
    }

    // --- Event bookings ---

    private EventResult? _event;
    private int? _eventId;

    private async Task<EventResult> SaveEventAsync(int? id, string resource, DateTime start, DateTime end, string responsible)
    {
        var admin = await driver.AdministratorAsync();
        DateTime? changedAt = null;
        if (id is not null)
        {
            changedAt = (await driver.WithAsync<EventService, EventSummary?>(s => s.GetAsync(admin, id.Value)))!.ChangedAt;
        }

        var input = new EventInput("Laser cutter introduction", null, start, end, null, null, driver.User(responsible).Id,
            [new EventResourceInput(driver.Resource(resource), EventResourceMode.Use, null)]);
        _event = await driver.WithAsync<EventService, EventResult>(s => s.SaveAsync(admin, id, changedAt, input, null));
        if (_event.Succeeded)
        {
            _eventId = _event.Id;
        }

        return _event;
    }

    private async Task<int> EventBookingAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.Bookings.Where(b => b.EventId == _eventId).Select(b => b.Id).SingleAsync();
    }

    private async Task EventAsync(string resource, string responsible, string start, string end)
    {
        await driver.CreateUserAsync(responsible, [Permissions.BookResources, Permissions.BookForOthers], act: false);
        var hours = new Slotter.OpeningHours.OpeningHoursSchedule { Name = "Long day" };
        hours.WeeklyWindows.Add(new Slotter.OpeningHours.WeeklyTimeWindow { DayOfWeek = DayOfWeek.Monday, StartMinute = 8 * 60, EndMinute = 18 * 60 });
        hours.WeeklyWindows.Add(new Slotter.OpeningHours.WeeklyTimeWindow { DayOfWeek = DayOfWeek.Tuesday, StartMinute = 8 * 60, EndMinute = 18 * 60 });
        var scheduleId = await driver.CreateScheduleAsync(hours);
        await ResourceAsync(resource, r => r.DefaultScheduleId = scheduleId);
        var result = await SaveEventAsync(null, resource, service.At(start), service.At(end), responsible);
        Assert.True(result.Succeeded, string.Join(", ", service.Texts(result.Problems)));
        _booking = await EventBookingAsync();
    }

    [Given(@"^the event ""Laser cutter introduction"" uses ""([^""]+)"" with responsible ""(\w+)""$")]
    public Task EventUses(string resource, string responsible) => EventAsync(resource, responsible, "09:45", "11:15");

    /// <summary>The responsible user holds "Book resources" and "Book for others".</summary>
    [Given(@"^""(\w+)"" is responsible for the event ""Laser cutter introduction"" that uses ""([^""]+)"" and does not hold ""View bookings""$")]
    public Task ResponsibleWithoutView(string responsible, string resource) => EventAsync(resource, responsible, "09:45", "11:15");

    [When(@"^""(\w+)"" tries to cancel the booking from the booking pages$")]
    public async Task CancelEventBooking(string userName) => await CancelAsync(userName, _booking!.Value);

    [Given(@"^the same event Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task SameEvent(string start, string end) => EventAsync("Laser cutter", "assistant", start, end);

    [When(@"^an authorized user tries to move the event to Tuesday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TriesToMoveEvent(string start, string end)
    {
        var result = await SaveEventAsync(_eventId, "Laser cutter", service.At(start, 1), service.At(end, 1), "assistant");
        Assert.Contains(result.Problems, p => p.Code == EventProblemCode.PeriodFixed);
    }

    [Then(@"^its booking keeps the interval Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task EventBookingKept(string start, string end)
    {
        var details = await DetailsAsync(await EventBookingAsync());
        Assert.Equal((service.At(start), service.At(end)), (details.Booking.Start, details.Booking.End));
    }

    [Given(@"^""([^""]+)"" is restricted to role ""(\w+)"" and ""(\w+)"" does not hold it$")]
    public async Task RestrictedToRole(string resource, string role, string userName)
    {
        await driver.CreateRoleAsync(role, [Permissions.BookResources]);
        await driver.CreateUserAsync(userName, [Permissions.BookResources, Permissions.BookForOthers], act: false);
        await driver.CreateResourceAsync(resource, accessRoles: [role]);
        _resource = resource;
    }

    [When(@"^an event using ""([^""]+)"" with responsible ""(\w+)"" is saved$")]
    public async Task EventSaved(string resource, string responsible) =>
        await SaveEventAsync(null, resource, service.At("13:00"), service.At("14:00"), responsible);

    [Then(@"^the save is rejected with ""([^""]+)""$")]
    public void EventRejected(string message)
    {
        Assert.False(_event!.Succeeded, "The event was saved.");
        service.AssertReported(_event.Problems, message);
    }

    [Given(@"^""([^""]+)"" is open Monday (\d\d:\d\d)–(\d\d:\d\d) for ""(\w+)""$")]
    public async Task OpenFor(string resource, string start, string end, string userName)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources, Permissions.BookForOthers], act: false);
        var hours = new Slotter.OpeningHours.OpeningHoursSchedule { Name = "Afternoon" };
        hours.WeeklyWindows.Add(Window(start, end));
        var scheduleId = await driver.CreateScheduleAsync(hours);
        await ResourceAsync(resource, r => r.DefaultScheduleId = scheduleId);
    }

    private static Slotter.OpeningHours.WeeklyTimeWindow Window(string start, string end) => new()
    {
        DayOfWeek = DayOfWeek.Monday,
        StartMinute = (int)TimeSpan.Parse(start).TotalMinutes,
        EndMinute = (int)TimeSpan.Parse(end).TotalMinutes,
    };

    [When(@"^an event using ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) with responsible ""(\w+)"" is saved$")]
    public async Task EventAtSaved(string resource, string start, string end, string responsible) =>
        await SaveEventAsync(null, resource, service.At(start), service.At(end), responsible);

    [Given(@"^""([^""]+)"" has 30-minute slots and ""(\w+)"" holds a role schedule open Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task RoleScheduleOpen(string resource, string userName, string start, string end)
    {
        await driver.CreateRoleAsync("Staff", [Permissions.BookResources, Permissions.BookForOthers]);
        await driver.CreateUserAsync(userName, [], act: false);
        await driver.AddToRoleAsync(userName, "Staff");
        var hours = new Slotter.OpeningHours.OpeningHoursSchedule { Name = "Staff hours" };
        hours.WeeklyWindows.Add(Window(start, end));
        var scheduleId = await driver.CreateScheduleAsync(hours);
        await ResourceAsync(resource, r => r.OwnRoleSchedules = [new ResourceRoleSchedule { RoleId = driver.RoleId("Staff"), ScheduleId = scheduleId }]);
    }

    [Then(@"^the event's booking Monday (\d\d:\d\d)–(\d\d:\d\d) is saved$")]
    public async Task EventBookingSaved(string start, string end)
    {
        Assert.True(_event!.Succeeded, string.Join(", ", service.Texts(_event.Problems)));
        var booking = (await FindAsync(await EventBookingAsync()))!;
        Assert.Null(booking.UserId);
        Assert.Equal(service.At(start), booking.Start);
        Assert.Equal(service.At(end), booking.End);
    }

    // --- Booking horizon ---

    /// <summary><paramref name="day"/> of the coming week (or of next week) at <paramref name="time"/>.</summary>
    private DateTime On(string day, string time, bool nextWeek) => service.At(time, ServiceSteps.Offset(day) + (nextWeek ? 7 : 0));

    [Given(@"^""([^""]+)"" with booking horizon (\d+) minutes and it is Monday (\d\d:\d\d)$")]
    public async Task WithHorizon(string resource, int minutes, string time)
    {
        await ResourceAsync(resource, r => r.BookingHorizonMinutes = minutes);
        driver.Server.SetLocal(service.At(time));
    }

    [Given(@"^""([^""]+)"" with booking horizon (\d+) minutes and it is Monday (\d\d:\d\d); ""(\w+)"" holds ""Book resources"" and ""Ignore booking horizon""$")]
    public async Task WithHorizonAndOverride(string resource, int minutes, string time, string userName)
    {
        await WithHorizon(resource, minutes, time);
        await driver.CreateUserAsync(userName, [Permissions.BookResources, Permissions.IgnoreBookingHorizon], act: false);
    }

    [Given(@"^""([^""]+)"" with booking horizon (\d+) minutes and it is Monday (\d\d:\d\d); ""(\w+)"" holds ""Book for others"" but not ""Ignore booking horizon""$")]
    public async Task WithHorizonAndStaff(string resource, int minutes, string time, string userName)
    {
        await WithHorizon(resource, minutes, time);
        await driver.CreateUserAsync(userName, StaffPermissions, act: false);
    }

    [When(@"^""(\w+)"" books ""([^""]+)"" for (\w+) (\d\d:\d\d)–(\d\d:\d\d)( next week|)$")]
    public async Task BooksOnDay(string userName, string resource, string day, string start, string end, string nextWeek) =>
        await BookAsync(userName, resource, On(day, start, nextWeek.Length > 0), On(day, end, nextWeek.Length > 0));

    [When(@"^""(\w+)"" books ""([^""]+)"" for ""(\w+)"" for (\w+) (\d\d:\d\d)–(\d\d:\d\d)( next week|)$")]
    public async Task BooksForOtherOnDay(string staff, string resource, string userName, string day, string start, string end, string nextWeek) =>
        await BookAsync(userName, (resource, null), On(day, start, nextWeek.Length > 0), On(day, end, nextWeek.Length > 0), actor: staff);

    [Then(@"^the booking is saved with the warning ""can be booked at most (\d+) days ahead""$")]
    public void SavedWithHorizonWarning(int days)
    {
        Saved();
        Assert.Contains(_result!.Warnings, w => w is { Code: BookingProblemCode.BeyondHorizon } && w.Count == days * 1440);
    }

    [Given(@"^""(\w+)"" has ""([^""]+)"" (\w+) (\d\d:\d\d)–(\d\d:\d\d) next week and ""\2"" now has booking horizon (\d+) minutes$")]
    public async Task BookingThenHorizon(string userName, string resource, string day, string start, string end, int minutes)
    {
        await ResourceAsync(resource);
        await UserAsync(userName);
        await driver.CreateUserAsync("assistant", StaffPermissions, act: false);
        _booking = await driver.BookAsync(userName, resource, On(day, start, true), On(day, end, true));
        var loaded = (await driver.WithAsync<ResourceService, Resource?>(r => r.GetAsync(driver.Resource(resource))))!;
        loaded.BookingHorizonMinutes = minutes;
        var saved = await driver.WithAsync<ResourceService, ResourceResult>(async r => await r.SaveAsync(await driver.AdministratorAsync(), loaded));
        Assert.True(saved.Succeeded, string.Join(", ", saved.Errors.Select(e => e.Code)));
    }

    [When(@"^""(\w+)"" changes the end to (\d\d:\d\d)$")]
    public async Task ChangesEndOnly(string staff, string end) =>
        await ChangeAsync(staff, _booking!.Value, (b, r) => r with { End = b.Start.Date + TimeSpan.Parse(end) });

    [Then(@"^the booking ends at (\d\d:\d\d)$")]
    public async Task EndsAtTime(string end)
    {
        Assert.True(_change!.Succeeded, string.Join(", ", service.Texts(_change.Problems)));
        var booking = (await FindAsync(_booking!.Value))!;
        Assert.Equal(TimeSpan.Parse(end), booking.End.TimeOfDay);
    }

    [When(@"^an event using ""([^""]+)"" (\w+) (\d\d:\d\d)–(\d\d:\d\d) next week is saved$")]
    public async Task EventNextWeekSaved(string resource, string day, string start, string end)
    {
        await driver.CreateUserAsync("assistant", [Permissions.BookResources], act: false);
        await SaveEventAsync(null, resource, On(day, start, true), On(day, end, true), "assistant");
    }

    [Then(@"^the event's booking is saved$")]
    public async Task EventBookingSavedAnyTime()
    {
        Assert.True(_event!.Succeeded, string.Join(", ", service.Texts(_event.Problems)));
        Assert.Null((await FindAsync(await EventBookingAsync()))!.UserId);
    }
}
