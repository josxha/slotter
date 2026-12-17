using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Configuration;
using Slotter.Events;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Booking for other users: the "Book for" step of the booking page.</summary>
public sealed partial class BookingUiSteps
{
    /// <summary>
    /// Role "Laser" has its own opening hours Monday 18:00–20:00. They apply to "jdoe" in addition to 12:00–18:00; a booking lies within one
    /// of them.
    /// </summary>
    [Given(@"^""(\w+)"" holds ""([^""]+)"" and ""([^""]+)"", and ""([^""]+)"" is bookable only by role ""([^""]+)"", which ""(\w+)"" holds and ""\1"" does not$")]
    public async Task StaffAndRoleResource(string staff, string first, string second, string resource, string role, string member)
    {
        await driver.CreateUserAsync(staff, [SlotterDriver.Permission(first), SlotterDriver.Permission(second)], act: false);
        await driver.CreateUserAsync(member, [Permissions.BookResources], act: false);
        await driver.CreateRoleAsync(role, [], member);
        var schedule = new OpeningHoursSchedule { Name = $"{role} hours" };
        schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = DayOfWeek.Monday, StartMinute = 18 * 60, EndMinute = 20 * 60 });
        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(resource, accessRoles: [role],
            configure: r =>
            {
                r.EndRule = EndRule.WithinOpeningHours;
                r.RoleSchedules = [new ResourceRoleSchedule { RoleId = driver.RoleId(role), ScheduleId = scheduleId }];
            });
        _resource = resource;
    }

    [When(@"^""(\w+)"" chooses ""(\w+)"" in ""Book for""$")]
    public async Task ChoosesBookFor(string staff, string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        if (driver.ResourceNames.Count == 0)
        {
            await driver.CreateResourceAsync(Prusa);
            await driver.CreateResourceAsync(Laser, accessFor: []);
        }

        await EnsureCanBookAsync(staff);
        await driver.SignInAsync(staff);
        var page = await driver.PageAsync();
        if (new Uri(page.Url).AbsolutePath == "/book")
        {
            // Opened by a Given step, e.g. from the calendar: the page asks for the user first (checked here, before the choice).
            await Expect(page.GetByTestId("book-for")).ToBeVisibleAsync();
            await Expect(page.GetByTestId("book-for-me")).ToBeVisibleAsync();
            await Expect(page.GetByTestId("book-for-continue")).ToBeVisibleAsync();
            await Expect(page.GetByTestId("booking-resources")).ToHaveCountAsync(0);
        }
        else
        {
            page = await driver.GotoAsync("/book");
        }

        await ChooseUserAsync(page, userName);
    }

    [Then(@"^""([^""]+)"" is offered with the start times of the opening hours that apply to ""(\w+)"", and the saved booking is for ""(\w+)""$")]
    public async Task OfferedForMember(string resource, string member, string bookedFor)
    {
        var page = await driver.PageAsync();
        await Chip(page, resource).ClickAsync();
        await DurationAsync(page, 1);
        await DayAsync(page, At("00:00"));
        await StartTimesAre("12:00, 12:30, 13:00, 13:30, 14:00, 14:30, 15:00, 15:30, 16:00, 16:30, 17:00, 18:00, 18:30 and 19:00");
        await StartButton(page, At("18:00")).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_Save"), Exact = true }).ClickAsync();
        await Expect(page).Not.ToHaveURLAsync(new Regex("/book$"));
        Assert.Equal(driver.User(bookedFor).Id, await LatestBookingUserAsync());
    }

    [Then(@"^all resources are offered, including those ""(\w+)"" has no access to$")]
    public async Task AllOffered(string userName)
    {
        var chips = (await driver.PageAsync()).GetByTestId("resource-chips").Locator(".mud-chip");
        await Expect(chips).ToHaveCountAsync(driver.ResourceNames.Count);
        foreach (var name in driver.ResourceNames)
        {
            await Expect(chips.Filter(new() { HasText = name })).ToHaveCountAsync(1);
        }
    }

    [Given(@"^the account of ""(\w+)"" is deactivated$")]
    public async Task Deactivated(string userName)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.UpdateUserAsync(userName, u => u.IsDeactivated = true);
    }

    /// <summary>"jdoe" is active and found first, so the search itself is shown to work.</summary>
    [When(@"^""(\w+)"" searches ""(\w+)"" in ""Book for""$")]
    public async Task SearchesBookFor(string staff, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.BookResources, Permissions.BookForOthers], act: false);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync(Prusa);
        await driver.SignInAsync(staff);
        var page = await driver.GotoAsync("/book");
        var field = page.GetByTestId("book-for");
        await field.FillAsync("jdoe");
        await Expect(page.GetByRole(AriaRole.Option).Filter(new() { HasText = "jdoe" })).ToBeVisibleAsync();
        await field.FillAsync(userName);
    }

    [Then(@"^""(\w+)"" is not offered, and a new booking for ""\1"" is rejected$")]
    public async Task NotOfferedAndRejected(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Option).Filter(new() { HasText = "jdoe" })).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Option).Filter(new() { HasText = userName })).ToHaveCountAsync(0);
        using var scope = driver.Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<BookingService>().CreateAsync(
            AccessControlFixture.Principal(driver.User(driver.Actor!)),
            new BookingRequest(driver.User(userName).Id, At("13:00"), At("14:00"), [new BookingRequestItem(driver.Resource(Prusa), [])]));
        Assert.Equal([BookingProblemCode.UserDeactivated], result.Problems.Select(p => p.Code));
    }

    [When(@"^""(\w+)"" saves a booking for ""(\w+)""$")]
    public async Task SavesFor(string staff, string userName)
    {
        await ChoosesBookFor(staff, userName);
        var page = await driver.PageAsync();
        await ChooseAsync(page, [Prusa], 1, At("13:00"));
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_Save"), Exact = true }).ClickAsync();
    }

    [Then(@"^the calendar opens instead of the booking$")]
    public async Task CalendarOpens()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/calendar"));
        Assert.Equal(driver.User("jdoe").Id, await LatestBookingUserAsync());
    }

    [Then(@"^only ""Book for"" and ""For me"" are shown, and the resources appear after ""(\w+)"" chooses a user or selects ""For me""$")]
    public async Task UserRequiredFirst(string staff)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("book-for")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("book-for-me")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("booking-resources")).ToHaveCountAsync(0);
        await page.GetByTestId("book-for-me").ClickAsync();
        await Expect(page.GetByTestId("booking-resources")).ToBeVisibleAsync();
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        page = await driver.GotoAsync("/book");
        await Expect(page.GetByTestId("booking-resources")).ToHaveCountAsync(0);
        await ChooseUserAsync(page, "jdoe");
        await Expect(page.GetByTestId("booking-resources")).ToBeVisibleAsync();
    }

    /// <summary>Resource 3 opens Monday 08:00–20:00, so the 10:00 of the link is a free start time.</summary>
    [Given(@"^""(\w+)"" holds ""([^""]+)"" and opens `/book\?resource=(\d+)&start=(\d{4}-\d\d-\d\d)T(\d\d:\d\d)&end=(\d{4}-\d\d-\d\d)T(\d\d:\d\d)` from the calendar$")]
    public async Task OpensFromCalendar(string staff, string permission, int resource, string startDate, string start, string endDate, string end)
    {
        (start, end) = (OnMonday(startDate, start), OnMonday(endDate, end));
        Assert.Equal(3, resource);
        var schedule = new OpeningHoursSchedule { Name = "Long day" };
        schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = DayOfWeek.Monday, StartMinute = 8 * 60, EndMinute = 20 * 60 });
        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await ResourceWithId3Async(Laser, r => r.DefaultScheduleId = scheduleId);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateUserAsync(staff, [SlotterDriver.Permission(permission)], act: false);
        await EnsureCanBookAsync(staff);
        await driver.SignInAsync(staff);
        await driver.GotoAsync(Link(resource, start, end));
        _resource = Laser;
        (_start, _end) = (At(start), At(end));
    }

    [Then(@"^before the choice only ""Book for"", ""For me"" and a hint to choose the user are shown, and after it resource (\d+) and the time are preselected if ""(\w+)"" may book them$")]
    public async Task PreselectedAfterChoice(int resource, string userName)
    {
        // The state before the choice is checked in the When step (see ChoosesBookFor).
        var page = await driver.PageAsync();
        await Expect(Chip(page, _resource!)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        Assert.Equal(resource, driver.Resource(_resource!));
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Period(_start, _end), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^no ""Book for"" field is shown$")]
    public async Task NoBookFor()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("booking-resources")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("book-for")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("book-for-me")).ToHaveCountAsync(0);
    }

    private async Task ChooseUserAsync(IPage page, string userName)
    {
        await page.GetByTestId("book-for").FillAsync(userName);
        await page.GetByRole(AriaRole.Option).Filter(new() { HasText = userName }).ClickAsync();
    }

    /// <summary>
    /// <c>/book</c> needs "Book resources" (see "Navigation entry and page access"). Staff in scenarios that name only "Book for others"
    /// get it through role "Booking"; the other permissions stay as the scenario says. Until the spec adds "Book resources" to these Givens,
    /// this keeps them consistent with "User without booking permission".
    /// </summary>
    private async Task EnsureCanBookAsync(string staff)
    {
        using var scope = driver.Server.Services.CreateScope();
        if (await scope.ServiceProvider.GetRequiredService<PermissionStore>().HasPermissionAsync(driver.User(staff).Id, Permissions.BookResources))
        {
            return;
        }

        if (driver.HasRole("Booking"))
        {
            await driver.AddToRoleAsync(staff, "Booking");
        }
        else
        {
            await driver.CreateRoleAsync("Booking", [Permissions.BookResources], staff);
        }
    }

    private async Task<string?> LatestBookingUserAsync()
    {
        using var scope = driver.Server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Slotter.Data.ApplicationDbContext>();
        return db.Bookings.OrderByDescending(b => b.Id).Select(b => b.UserId).FirstOrDefault();
    }
}
