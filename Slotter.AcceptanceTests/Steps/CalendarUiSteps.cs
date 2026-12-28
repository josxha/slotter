using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Events;
using Slotter.OpeningHours;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Booking calendar. "Monday" is the app's today. Dates the spec names (2 to 9 March 2026, starting on a Monday) are moved to the same
/// weekday of the app's week, so they keep their weekday and order. Resources open Monday–Friday 12:00–18:00 unless a step says otherwise.
/// </summary>
[Binding]
[Scope(Feature = "booking-calendar")]
public sealed class CalendarUiSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";
    private const string Prusa = "Prusa MK4";
    private const string Event = "Laser cutter introduction";

    /// <summary>The Monday the spec's dates start from.</summary>
    private static readonly DateTime SpecMonday = new(2026, 3, 2);

    private const string ViewKey = "slotter.calendar.view";

    private int? _bookingId;
    private int? _blockId;
    private int? _eventId;
    private string? _resource;
    private (DateTime Start, DateTime End) _booked;
    private DateTime? _dragStart;

    // --- Navigation and views ---

    [Given(@"^the calendar shows \w+ (\d+ \w+ \d{4}) and resources are open Monday to Friday$")]
    [Given(@"^the calendar shows \w+ (\d+ \w+ \d{4}), the shown resources are closed on the weekend for every role and nothing is booked then$")]
    public async Task CalendarShows(string date)
    {
        await driver.CreateResourceAsync(Laser);
        await OpenAsync(Mapped(date), "day");
    }

    [When(@"^the user selects next day$")]
    [When(@"^the user selects next$")]
    public async Task Next() => await (await driver.PageAsync()).GetByTestId("calendar-next").ClickAsync();

    [Then(@"^\w+ (\d+ \w+ \d{4}) is shown and the URL contains `date=(\d{4}-\d\d-\d\d)`$")]
    public async Task ShownWithUrl(string date, string urlDate)
    {
        Assert.Equal(Mapped(date), Mapped(DateTime.ParseExact(urlDate, "yyyy-MM-dd", CultureInfo.InvariantCulture)));
        await ExpectDayShownAsync(Mapped(date));
    }

    [Then(@"^\w+ (\d+ \w+ \d{4}) is shown$")]
    public Task DayShown(string date) => ExpectDayShownAsync(Mapped(date));

    /// <summary>The app's clock moves to Sunday, the day before the app's Monday; the calendar first shows that Monday.</summary>
    [Given(@"^today is Sunday and nothing is open$")]
    public async Task TodayIsSunday()
    {
        await driver.CreateResourceAsync(Laser);
        driver.Server.SetLocal(driver.Day(-1, 9));
        await OpenAsync(driver.Day(0, 0), "day");
    }

    [When(@"^the user selects today$")]
    public async Task SelectToday() => await (await driver.PageAsync()).GetByTestId("calendar-today").ClickAsync();

    [Then(@"^Sunday is shown with ""([^""]+)""$")]
    public async Task SundayShown(string message)
    {
        await ExpectDayShownAsync(driver.Day(-1, 0));
        await Expect((await driver.PageAsync()).GetByTestId("calendar-empty")).ToHaveTextAsync(message);
    }

    [Given(@"^the shown resources open Monday to Friday for some role and no booking exists on the weekend$")]
    public async Task OpenWeekdays() => await driver.CreateResourceAsync(Laser);

    [When(@"^the user selects ""Week"" for \w+ (\d+ \w+ \d{4}) in English$")]
    public async Task SelectWeek(string date)
    {
        var page = await OpenAsync(Mapped(date), "day");
        await page.GetByTestId("calendar-view").GetByText(driver.Text("Calendar_Week"), new() { Exact = true }).ClickAsync();
    }

    [Then(@"^the grids for Monday (\d+) to Friday (\d+) March are shown and the URL contains `view=week`$")]
    public async Task WeekdayGrids(int monday, int friday)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("view=week"));
        var first = Mapped(new DateTime(2026, 3, monday));
        var days = Enumerable.Range(0, friday - monday + 1).Select(i => first.AddDays(i).ToString("D", driver.Culture)).ToArray();
        await Expect(page.GetByTestId("calendar-day")).ToHaveTextAsync(days);
    }

    [Given(@"^""([^""]+)"" opens Saturday (\d\d:\d\d)–(\d\d:\d\d) only for role ""([^""]+)"" and ""(\w+)"" is not in ""\4""$")]
    public async Task SaturdayForRole(string resource, string start, string end, string role, string userName)
    {
        await driver.CreateRoleAsync(role, []);
        var schedule = new OpeningHoursSchedule { Name = $"{role} Saturday" };
        schedule.WeeklyWindows.Add(Window(DayOfWeek.Saturday, start, end));
        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(resource, configure: r => r.OwnRoleSchedules = [new ResourceRoleSchedule { RoleId = driver.RoleId(role), ScheduleId = scheduleId }]);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        _resource = resource;
    }

    [When(@"^""(\w+)"" opens the week view$")]
    public async Task OpensWeek(string userName)
    {
        await driver.SignInAsync(userName);
        await driver.GotoAsync(Url(driver.Day(0, 0), "week"));
    }

    /// <summary>Saturday is the sixth day of the app's week; its grid uses the hours of the whole week, all of them closed for the user.</summary>
    [Then(@"^Saturday is shown and ""([^""]+)"" is marked as closed on Saturday$")]
    public async Task SaturdayClosed(string resource)
    {
        var page = await driver.PageAsync();
        var saturday = driver.Day(5, 0).ToString("D", driver.Culture);
        await Expect(page.GetByTestId("calendar-day").Filter(new() { HasText = saturday })).ToHaveCountAsync(1);
        var grid = page.GetByTestId("calendar-day").Filter(new() { HasText = saturday }).Locator("xpath=following-sibling::div[1]");
        var row = Rows(grid, resource).First;
        await Expect(row.Locator(".cal-closed")).ToHaveCountAsync(1);
        var (left, width) = Position(await row.Locator(".cal-closed").GetAttributeAsync("style"));
        Assert.Equal(0, left, 1);
        Assert.Equal(100, width, 1);
    }

    [Given(@"^the week view shows the week of Monday (\d+ \w+ \d{4})$")]
    public async Task WeekShows(string date)
    {
        await driver.CreateResourceAsync(Laser);
        await OpenAsync(Mapped(date), "week");
    }

    [Then(@"^the week of Monday (\d+ \w+ \d{4}) is shown$")]
    public async Task WeekShown(string date)
    {
        var page = await driver.PageAsync();
        var monday = Mapped(date);
        await Expect(page).ToHaveURLAsync(new Regex($"date={monday:yyyy-MM-dd}"));
        await Expect(page.GetByTestId("calendar-day").First).ToHaveTextAsync(monday.ToString("D", driver.Culture));
    }

    [Given(@"^""([^""]+)"" in group ""([^""]+)"" and ""([^""]+)"" in group ""([^""]+)""$")]
    public async Task ResourcesInGroups(string first, string firstGroup, string second, string secondGroup)
    {
        await ResourceInGroupAsync(first, firstGroup);
        await ResourceInGroupAsync(second, secondGroup);
    }

    [When(@"^the user selects the group ""([^""]+)""$")]
    public async Task SelectGroup(string group)
    {
        var page = await OpenAsync(driver.Day(0, 0), "day");
        await Expect(page.Locator(".cal-name")).ToHaveCountAsync(1 + driver.ResourceNames.Count);
        await page.GetByTestId("calendar-groups").Locator(".mud-chip").Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(group) + "$") }).ClickAsync();
    }

    [Then(@"^only the row ""([^""]+)"" is shown$")]
    public async Task OnlyRow(string resource)
    {
        var names = (await driver.PageAsync()).GetByTestId("calendar-row").Locator(".cal-name");
        await Expect(names).ToHaveTextAsync([resource]);
    }

    [Given(@"^""([^""]+)"" and ""([^""]+)"" in group ""([^""]+)"" and ""([^""]+)"" in group ""([^""]+)""$")]
    public async Task ThreeResourcesInGroups(string first, string second, string group, string third, string thirdGroup)
    {
        await ResourceInGroupAsync(first, group);
        await ResourceInGroupAsync(second, group);
        await ResourceInGroupAsync(third, thirdGroup);
    }

    [When(@"^the user selects the resource ""([^""]+)""$")]
    public async Task SelectResource(string resource)
    {
        _resource = resource;
        var page = await OpenAsync(driver.Day(0, 0), "day");
        await Expect(page.Locator(".cal-name")).ToHaveCountAsync(1 + driver.ResourceNames.Count);
        await ChooseResourceAsync(page, resource);
    }

    [When(@"^the user selects the group ""([^""]+)"" and the resource ""([^""]+)""$")]
    public async Task SelectGroupAndResource(string group, string resource)
    {
        await SelectGroup(group);
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"group={await driver.GroupAsync(group)}"));
        await ChooseResourceAsync(page, resource);
    }

    [Then(@"^the URL contains the resource$")]
    public async Task UrlContainsResource() =>
        await Expect(await driver.PageAsync()).ToHaveURLAsync(new Regex($"resource={driver.Resource(_resource!)}"));

    [Then(@"^the rows ""([^""]+)"" and ""([^""]+)"" are shown and ""([^""]+)"" is not$")]
    public async Task RowsShown(string first, string second, string hidden)
    {
        var names = (await driver.PageAsync()).GetByTestId("calendar-row").Locator(".cal-name");
        await Expect(names).ToHaveTextAsync([first, second]);
        await Expect(names.Filter(new() { HasText = hidden })).ToHaveCountAsync(0);
    }

    /// <summary>Opens the resource filter, searches <paramref name="resource"/>, ticks it and closes the list.</summary>
    private async Task ChooseResourceAsync(IPage page, string resource)
    {
        var field = page.GetByRole(AriaRole.Combobox, new() { Name = driver.Text("Calendar_Resources") });
        await field.ClickAsync();
        var search = page.Locator(".mud-popover-open").GetByPlaceholder(driver.Text("Calendar_ResourceSearch"));
        await search.ClickAsync();
        await search.PressSequentiallyAsync(resource, new() { Delay = 100 });
        await Expect(search).ToHaveValueAsync(resource);
        var items = page.Locator(".mud-popover-open label.mud-checkbox");
        await Expect(items).ToHaveTextAsync([resource]);
        await items.ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"resource={driver.Resource(resource)}"));
        await page.Keyboard.PressAsync("Escape");
        await Expect(field).ToHaveValueAsync(new Regex("(^|, )" + Regex.Escape(resource) + "(,|$)"));
    }

    // --- Time range and entries ---

    [Given(@"^""([^""]+)"" opens Monday 12:00–18:00 and ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TwoOpeningHours(string first, string second, string start, string end)
    {
        await driver.CreateResourceAsync(first);
        await ResourceWithHoursAsync(second, DayOfWeek.Monday, start, end);
    }

    [Given(@"^the set ""([^""]+)"" with the members ""([^""]+)"" and ""([^""]+)""$")]
    public async Task SetWithMembers(string set, string first, string second) => await driver.CreateSetAsync(set, [first, second]);

    [Given(@"^the set ""([^""]+)"" with (\d+) members and a block of the member ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task SetWithBlockedMember(string set, int members, string member, string start, string end, string reason)
    {
        await driver.CreateSetAsync(set, [.. Enumerable.Range(1, members - 1).Select(i => $"{set} {i}"), member]);
        await driver.CreateBlockedTimeAsync([member], At(start), At(end), reason);
    }

    [Then(@"^""([^""]+)"" has rows and ""([^""]+)"" and ""([^""]+)"" have none$")]
    public async Task OnlySetRows(string set, string first, string second)
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page, set).First).ToBeVisibleAsync();
        await Expect(Rows(page, first)).ToHaveCountAsync(0);
        await Expect(Rows(page, second)).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("calendar")).Not.ToContainTextAsync(first);
    }

    [Then(@"^one row of ""([^""]+)"" shows ""Blocked"" with ""([^""]+)"" and no row or entry names ""([^""]+)""$")]
    public async Task MemberBlockInSetRow(string set, string reason, string member)
    {
        var page = await driver.PageAsync();
        var blocked = Entries(Rows(page, set)).Filter(new() { HasText = reason });
        await Expect(blocked).ToHaveCountAsync(1);
        await Expect(page.GetByTestId("calendar")).Not.ToContainTextAsync(member);
    }

    [When(@"^the user opens (Monday|Sunday)$")]
    public async Task OpensDay(string day) => await OpenAsync(day == "Monday" ? driver.Day(0, 0) : driver.Day(6, 0), "day");

    [Then(@"^the columns span (\d\d):00–(\d\d):00 and ""([^""]+)"" is marked as closed (\d\d):00–(\d\d):00$")]
    public async Task ColumnsAndClosed(int from, int to, string resource, int closedFrom, int closedTo)
    {
        var page = await driver.PageAsync();
        var hours = Enumerable.Range(from, to - from).Select(h => driver.Day(0, h).ToString("t", driver.Culture)).ToArray();
        await Expect(page.Locator(".cal-head .cal-hour")).ToHaveTextAsync(hours);
        var closed = Rows(page, resource).Locator(".cal-closed");
        await Expect(closed).ToHaveCountAsync(1);
        var (left, width) = Position(await closed.GetAttributeAsync("style"));
        Assert.Equal(100.0 * (closedFrom - from) / (to - from), left, 1);
        Assert.Equal(100.0 * (closedTo - closedFrom) / (to - from), width, 1);
    }

    [Given(@"^""([^""]+)"" is the only resource, opens Monday 12:00–18:00 and is booked Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task OnlyResourceBooked(string resource, string start, string end)
    {
        _resource = resource;
        if (At(start).Hour >= 18)
        {
            // Booked while the resource was open longer; the opening hours changed afterwards.
            await ResourceWithHoursAsync(resource, DayOfWeek.Monday, "12:00", end, scheduleName: "Long hours");
            _booked = (At(start), At(end));
            await BookAsync(resource, start, end);
            using var scope = driver.Server.Services.CreateScope();
            var hours = scope.ServiceProvider.GetRequiredService<OpeningHoursService>();
            var schedule = (await hours.GetAsync(driver.Schedule("Long hours")))!;
            schedule.WeeklyWindows.Single().EndMinute = 18 * 60;
            Assert.True((await hours.SaveAsync(await driver.AdminAsync(), schedule)).Succeeded);
            return;
        }

        await driver.CreateResourceAsync(resource, configure: r => r.EndRule = EndRule.EndMayExceed);
        _booked = (At(start), At(end));
        await BookAsync(resource, start, end);
    }

    [Given(@"^""([^""]+)"" is the only resource, opens Monday 12:00–18:00 and is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task OnlyResourceBlocked(string resource, string start, string end, string reason) =>
        await Blocked(resource, start, end, reason);

    [Then(@"^the columns span (\d\d):00–(\d\d):00$")]
    public async Task ColumnsSpan(int from, int to)
    {
        var hours = Enumerable.Range(from, to - from).Select(h => driver.Day(0, h).ToString("t", driver.Culture)).ToArray();
        await Expect((await driver.PageAsync()).Locator(".cal-head .cal-hour")).ToHaveTextAsync(hours);
    }

    [Then(@"^the columns span (\d\d):00–(\d\d):00 and the booking shows ""(\d\d:\d\d)–(\d\d:\d\d)""$")]
    public async Task ColumnsSpanAndBooking(int from, int to, string start, string end)
    {
        await ColumnsSpan(from, to);
        await Expect(Entries(await driver.PageAsync()).Locator(".cal-time")).ToHaveTextAsync(Interval(start, end));
    }

    [Given(@"^no resource opens on Sunday and no booking exists on Sunday$")]
    public async Task ClosedSunday() => await driver.CreateResourceAsync(Laser);

    [Then(@"^the page shows ""([^""]+)""$")]
    public async Task PageShows(string message) => await Expect((await driver.PageAsync()).GetByTestId("calendar-empty")).ToHaveTextAsync(message);

    [Given(@"^a cancelled booking of ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task CancelledBooking(string resource, string start, string end)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync("bsmith", [Permissions.BookResources], act: false);
        await driver.CancelBookingAsync(await driver.BookAsync("bsmith", resource, At(start), At(end)));
    }

    [Then(@"^no booking is shown for ""([^""]+)"" (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task NoBooking(string resource, string start, string end)
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page, resource)).ToHaveCountAsync(1);
        await Expect(Entries(Rows(page, resource))).ToHaveCountAsync(0);
        await Expect(Slot(Rows(page, resource), At(start))).ToHaveClassAsync(new Regex(@"\bfree\b"));
    }

    [Given(@"^""([^""]+)"" is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task Blocked(string resource, string start, string end, string reason)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateBlockedTimeAsync([resource], At(start), At(end), reason);
    }

    [Given(@"^""([^""]+)"" is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)"" and ""(\w+)"" holds (no permission|""[^""]+"")$")]
    public async Task BlockedAndViewer(string resource, string start, string end, string reason, string viewer, string holds)
    {
        var permission = holds == "no permission" ? null : holds.Trim('"');
        await driver.CreateResourceAsync(resource);
        _blockId = await driver.CreateBlockedTimeAsync([resource], At(start), At(end), reason);
        _resource = resource;
        await driver.CreateUserAsync(viewer, string.IsNullOrEmpty(permission) ? [] : [SlotterDriver.Permission(permission)], act: false);
    }

    [When(@"^""(\w+)"" opens Monday and selects the block$")]
    public Task UserOpensAndSelectsBlock(string userName) => UserOpensAndSelects(userName);

    [Then(@"^""Blocked: ([^""]+)"" is shown without a link$")]
    public async Task BlockWithoutLink(string reason)
    {
        var entry = Entries(Rows(await driver.PageAsync(), _resource!));
        await Expect(entry).ToContainTextAsync(driver.Text("Calendar_Blocked", reason));
        await Expect(entry).ToHaveJSPropertyAsync("tagName", "DIV");
    }

    [Then(@"^the form of the block opens$")]
    public async Task BlockFormOpens()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex($@"/blocks/{_blockId}\?returnUrl=calendar"));
        await Expect(page.GetByLabel(driver.Text("Blocked_Field_Reason"))).ToBeVisibleAsync();
    }

    [Then(@"^the row ""([^""]+)"" shows ""([^""]+)""$")]
    public async Task RowShows(string resource, string text) =>
        await Expect(Entries(Rows(await driver.PageAsync(), resource))).ToContainTextAsync([text]);

    // --- Compact rows ---

    [Given(@"^""([^""]+)"" with (\d+) instances is booked Monday (\d\d:\d\d)–(\d\d:\d\d) and (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TwoBookings(string resource, int instances, string start1, string end1, string start2, string end2)
    {
        await InstancesAsync(resource, instances);
        await BookAsync(resource, start1, end1);
        await BookAsync(resource, start2, end2);
    }

    [Given(@"^""([^""]+)"" with (\d+) instances is booked Monday (\d\d:\d\d)–(\d\d:\d\d) twice$")]
    public async Task BookedTwice(string resource, int instances, string start, string end)
    {
        await InstancesAsync(resource, instances);
        await BookAsync(resource, start, end);
        await BookAsync(resource, start, end);
    }

    [Given(@"^""([^""]+)"" with (\d+) instances has no booking on Monday$")]
    public Task NoBookings(string resource, int instances) => InstancesAsync(resource, instances);

    [Given(@"^""([^""]+)"" with 1 instance is booked Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task OneInstanceBooked(string resource, string start, string end)
    {
        await InstancesAsync(resource, 1);
        await BookAsync(resource, start, end);
        _booked = (At(start), At(end));
    }

    [Given(@"^""([^""]+)"" with 1 instance, buffer after (\d+), is booked Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedWithBufferAfter(string resource, int after, string start, string end)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.BufferAfterMinutes = after);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        _resource = resource;
        await BookAsync(resource, start, end);
        _booked = (At(start), At(end));
    }

    [Then(@"^the row ""([^""]+)"" marks (\d\d:\d\d)–(\d\d:\d\d) as buffer$")]
    public async Task MarksBuffer(string resource, string start, string end)
    {
        var buffers = Rows(await driver.PageAsync(), resource).GetByTestId("calendar-buffer");
        await Expect(buffers).ToHaveCountAsync(1);
        await Expect(buffers).ToHaveAttributeAsync("data-start", $"{At(start):yyyy-MM-ddTHH:mm}");
        await Expect(buffers).ToHaveAttributeAsync("data-end", $"{At(end):yyyy-MM-ddTHH:mm}");
    }

    [Then(@"^the slot (\d\d:\d\d) is not free$")]
    public async Task SlotNotFree(string time)
    {
        var row = Rows(await driver.PageAsync(), _resource!);
        await Expect(Slot(row, At(time))).ToBeAttachedAsync();
        await Expect(Slot(row, At(time))).Not.ToHaveClassAsync(new Regex(@"\bfree\b"));
        // The slot after the buffer is free again, so the mark is the buffer and not a closed or past slot.
        await Expect(Slot(row, _booked.End.AddMinutes(30))).ToHaveClassAsync(new Regex(@"\bfree\b"));
    }

    [Given(@"^""([^""]+)"" with (\d+) instances has (\d+) instances? blocked Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task PartlyBlocked(string resource, int instances, int blocked, string start, string end)
    {
        await InstancesAsync(resource, instances);
        await driver.CreateBlockedTimeAsync([resource], At(start), At(end), "Maintenance", blocked);
    }

    [Given(@"^""([^""]+)"" with (\d+) instances has both instances blocked all Monday$")]
    public async Task BlockedAllDay(string resource, int instances)
    {
        await InstancesAsync(resource, instances);
        await driver.CreateBlockedTimeAsync([resource], At("00:00"), At("00:00", 1), "Maintenance");
    }

    /// <summary>The resource opens Monday 08:00–18:00, so the slots after the blocked time are open.</summary>
    [Given(@"^""([^""]+)"" with (\d+) instances has both instances blocked Monday (\d\d:\d\d)–(\d\d:\d\d) and is open until 18:00$")]
    public async Task BlockedSomeHours(string resource, int instances, string start, string end)
    {
        await ResourceWithHoursAsync(resource, DayOfWeek.Monday, "08:00", "18:00", r => r.Instances = instances);
        await driver.CreateBlockedTimeAsync([resource], At(start), At(end), "Maintenance");
        driver.Server.SetLocal(At("07:00"));
    }

    /// <summary>The resource opens Monday 08:00–18:00 and the clock stands at 07:00, so both blocked times lie in the grid.</summary>
    [Given(@"^""([^""]+)"" with (\d+) instances has 1 instance blocked Monday (\d\d:\d\d)–(\d\d:\d\d) and 1 instance blocked (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TwoBlockedTimes(string resource, int instances, string start1, string end1, string start2, string end2)
    {
        await ResourceWithHoursAsync(resource, DayOfWeek.Monday, "08:00", "18:00", r => r.Instances = instances);
        driver.Server.SetLocal(At("07:00"));
        await driver.CreateBlockedTimeAsync([resource], At(start1), At(end1), "First", 1);
        await driver.CreateBlockedTimeAsync([resource], At(start2), At(end2), "Second", 1);
    }

    [Given(@"^""([^""]+)"" with (\d+) instances has all instances blocked Monday (\d\d:\d\d)–(\d\d:\d\d) and a booking (\d\d:\d\d)–(\d\d:\d\d) was kept$")]
    public async Task FullBlockKeepsBooking(string resource, int instances, string start, string end, string bookingStart, string bookingEnd)
    {
        await InstancesAsync(resource, instances);
        await BookAsync(resource, bookingStart, bookingEnd);
        await driver.CreateBlockedTimeAsync([resource], At(start), At(end), "Maintenance");
    }

    [Then(@"^""([^""]+)"" has (\d+) rows: (\d+) with one booking each and a free row$")]
    public async Task RowsWithOneBookingEach(string resource, int count, int booked)
    {
        _resource = resource;
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(count);
        for (var i = 0; i < booked; i++)
        {
            await Expect(Entries(rows.Nth(i))).ToHaveCountAsync(1);
        }

        await Expect(Entries(rows.Nth(count - 1))).ToHaveCountAsync(0);
    }

    /// <summary>Also checks that the other rows have no name.</summary>
    [Then(@"^only the top row is named ""([^""]+)""$")]
    public async Task OnlyTopRowNamed(string name)
    {
        var rows = Rows(await driver.PageAsync(), _resource!);
        await Expect(rows.First.Locator(".cal-name")).ToHaveTextAsync(name);
        var count = await rows.CountAsync();
        Assert.True(count > 1);
        for (var i = 1; i < count; i++)
        {
            await Expect(rows.Nth(i).Locator(".cal-name")).ToHaveTextAsync("");
        }
    }

    [Then(@"^""([^""]+)"" has 2 rows: 1 with both bookings and a free row$")]
    public async Task BothInOneRow(string resource)
    {
        _resource = resource;
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(Entries(rows.Nth(0))).ToHaveCountAsync(2);
        await Expect(Entries(rows.Nth(1))).ToHaveCountAsync(0);
    }

    [Then(@"^""([^""]+)"" has 1 row named ""([^""]+)""$")]
    public async Task OnlyFreeRow(string resource, string name)
    {
        _resource = resource;
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(1);
        await ExpectFreeRowAsync(rows, name);
    }

    [Then(@"^""([^""]+)"" has (\d+) rows with one booking each and no free row$")]
    public async Task RowsFullNoFree(string resource, int count)
    {
        _resource = resource;
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(count);
        for (var i = 0; i < count; i++)
        {
            await Expect(Entries(rows.Nth(i))).ToHaveCountAsync(1);
        }
    }

    [Then(@"^the slots outside (\d\d:\d\d)–(\d\d:\d\d) are selectable in both rows$")]
    public async Task SelectableOutside(string start, string end)
    {
        var rows = Rows(await driver.PageAsync(), _resource!);
        for (var i = 0; i < 2; i++)
        {
            var row = rows.Nth(i);
            await Expect(SlotBefore(row, At(start))).ToHaveClassAsync(new Regex(@"\bfree\b"));
            foreach (var at in await SlotStartsAsync(row, At(start), At(end)))
            {
                await Expect(Slot(row, at)).Not.ToHaveClassAsync(new Regex(@"\bfree\b"));
            }

            await Expect(Slot(row, At(end))).ToHaveClassAsync(new Regex(@"\bfree\b"));
        }
    }

    [Then(@"^""([^""]+)"" has 2 rows: 1 with the block and a free row$")]
    public async Task OneBlockedRow(string resource)
    {
        _resource = resource;
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(rows.Nth(0).Locator(".cal-blocked")).ToHaveCountAsync(1);
        await Expect(Entries(rows.Nth(1))).ToHaveCountAsync(0);
    }

    [Then(@"^""([^""]+)"" has (\d+) rows with the blocks? and no free row$")]
    public async Task BlockedRowsNoFree(string resource, int count)
    {
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(count);
        for (var i = 0; i < count; i++)
        {
            await Expect(rows.Nth(i).Locator(".cal-blocked")).Not.ToHaveCountAsync(0);
        }
    }

    [Then(@"^""([^""]+)"" has (\d+) rows without free row$")]
    public async Task RowsWithoutFree(string resource, int count)
    {
        _resource = resource;
        await Expect(Rows(await driver.PageAsync(), resource)).ToHaveCountAsync(count);
    }

    [Then(@"^the slots from (\d\d:\d\d) are selectable in both rows$")]
    public async Task SelectableFrom(string from)
    {
        var rows = Rows(await driver.PageAsync(), _resource!);
        for (var i = 0; i < 2; i++)
        {
            await Expect(Slot(rows.Nth(i), At(from))).ToHaveClassAsync(new Regex(@"\bfree\b"));
            await Expect(SlotBefore(rows.Nth(i), At(from))).Not.ToHaveClassAsync(new Regex(@"\bfree\b"));
        }
    }

    [Then(@"^""([^""]+)"" has one row with the booking and free slots before and after it$")]
    public async Task OneRowWithBooking(string resource)
    {
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(Entries(rows)).ToHaveCountAsync(1);
        await Expect(SlotBefore(rows, _booked.Start)).ToHaveClassAsync(new Regex(@"\bfree\b"));
        await Expect(Slot(rows, _booked.Start)).Not.ToHaveClassAsync(new Regex(@"\bfree\b"));
        await Expect(Slot(rows, _booked.End)).ToHaveClassAsync(new Regex(@"\bfree\b"));
    }

    [Then(@"^""([^""]+)"" has (\d+) rows with the block, the booking is shown on top of one of them, and there is no free row$")]
    public async Task BookingOnTop(string resource, int count)
    {
        var rows = Rows(await driver.PageAsync(), resource);
        await Expect(rows).ToHaveCountAsync(count);
        for (var i = 0; i < count; i++)
        {
            await Expect(rows.Nth(i).Locator(".cal-blocked")).ToHaveCountAsync(1);
        }

        await Expect(rows.Locator(".cal-booked, .cal-own")).ToHaveCountAsync(1);
        await Expect(rows.Locator(".cal-booked, .cal-own")).ToBeVisibleAsync();
    }

    // --- Details only for viewers ---

    [Given(@"^""(\w+)"" booked ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) and ""(\w+)"" does not hold ""View bookings""$")]
    public async Task OtherBooked(string owner, string resource, string start, string end, string viewer)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(owner, [Permissions.BookResources], act: false);
        await driver.CreateUserAsync(viewer, [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync(owner, resource, At(start), At(end));
        _resource = resource;
    }

    [Given(@"^""(\w+)"" booked ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) and does not hold ""View bookings""$")]
    public async Task OwnBooked(string owner, string resource, string start, string end)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(owner, [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync(owner, resource, At(start), At(end));
        _resource = resource;
    }

    /// <summary>"anna" is named "Anna Smith".</summary>
    [Given(@"^""(\w+)"" holds ""View bookings"" and ""(\w+)"" booked ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task ViewerAndBooking(string viewer, string owner, string resource, string start, string end)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(viewer, [Permissions.BookResources, Permissions.ViewBookings], act: false);
        await driver.CreateUserAsync(owner, [Permissions.BookResources], act: false);
        await driver.SetNameAsync(owner, "Anna", "Smith");
        _bookingId = await driver.BookAsync(owner, resource, At(start), At(end));
        _resource = resource;
    }

    [Given(@"^""(\w+)"" holds ""View bookings"", is named ""(\S+) (\S+)"" and booked ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task ViewerOwnBooking(string viewer, string first, string last, string resource, string start, string end)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(viewer, [Permissions.BookResources, Permissions.ViewBookings], act: false);
        await driver.SetNameAsync(viewer, first, last);
        _bookingId = await driver.BookAsync(viewer, resource, At(start), At(end));
        _resource = resource;
    }

    [When(@"^""(\w+)"" opens Monday$")]
    public async Task UserOpensMonday(string userName)
    {
        await driver.SignInAsync(userName);
        await driver.GotoAsync(Url(driver.Day(0, 0), "day"));
    }

    [When(@"^""(\w+)"" opens Monday and selects the (?:booking|entry)$")]
    public async Task UserOpensAndSelects(string userName)
    {
        await UserOpensMonday(userName);
        await Entries(await driver.PageAsync()).First.ClickAsync();
    }

    [Then(@"^""Booked (\d\d:\d\d)–(\d\d:\d\d)"" is shown without ""(\w+)"" and without a link$")]
    public async Task BookedWithoutName(string start, string end, string owner)
    {
        var entry = Entries(Rows(await driver.PageAsync(), _resource!));
        await Expect(entry).ToHaveTextAsync($"{driver.Text("Calendar_Booked")} {Interval(start, end)}");
        await Expect(entry).Not.ToContainTextAsync(owner);
        await Expect(entry).ToHaveJSPropertyAsync("tagName", "DIV");
    }

    [Then(@"^""My booking"" is shown distinguishable as own booking and the details page of the booking opens$")]
    public async Task MyBookingOpens()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex($@"/bookings/{_bookingId}\?returnUrl=calendar"));
        await page.GoBackAsync();
        var entry = Entries(Rows(page, _resource!));
        await Expect(entry).ToHaveTextAsync(new Regex("^" + Regex.Escape(driver.Text("Calendar_MyBooking")) + " "));
        await Expect(entry).ToHaveClassAsync(new Regex(@"\bcal-own\b"));
    }

    [Then(@"^the booking shows ""([^""]+)"" and opens its details page$")]
    public async Task ShowsNameAndOpens(string name)
    {
        var page = await driver.PageAsync();
        var entry = Entries(Rows(page, _resource!));
        await Expect(entry).ToContainTextAsync(name);
        await Expect(entry).Not.ToHaveClassAsync(new Regex(@"\bcal-own\b"));
        await entry.ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex($@"/bookings/{_bookingId}\?returnUrl=calendar"));
    }

    [Then(@"^the booking shows ""([^""]+)"" distinguishable as own booking$")]
    public async Task ShowsNameAsOwn(string name)
    {
        var entry = Entries(Rows(await driver.PageAsync(), _resource!));
        await Expect(entry).ToContainTextAsync(name);
        await Expect(entry).ToHaveClassAsync(new Regex(@"\bcal-own\b"));
    }

    // --- Booking from the calendar ---

    /// <summary>"Prusa MK4" is bookable for the user, so the calendar shows that resource names link where allowed.</summary>
    [Given(@"^""(\w+)"" has no booking access to ""([^""]+)""$")]
    public async Task NoAccess(string userName, string resource)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync(resource, accessFor: []);
        await driver.CreateResourceAsync(Prusa);
        _resource = resource;
    }

    [When(@"^""(\w+)"" opens the calendar$")]
    public Task OpensCalendar(string userName) => UserOpensMonday(userName);

    [Then(@"^""([^""]+)"" is shown without link$")]
    public async Task WithoutLink(string resource)
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page, resource).Locator(".cal-name")).ToHaveTextAsync(resource);
        await Expect(Rows(page, resource).Locator(".cal-name a")).ToHaveCountAsync(0);
        await Expect(Rows(page, Prusa).Locator(".cal-name a")).ToHaveTextAsync(Prusa);
    }

    [Given(@"^""([^""]+)"" \(slot (\d+)\) is free Monday (\d\d:\d\d)–(\d\d:\d\d) and ""(\w+)"" may book it$")]
    public async Task FreeSlot(string resource, int slot, string start, string end, string userName)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.SlotMinutes = slot);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        _resource = resource;
    }

    [Given(@"^""([^""]+)"" with slot (\d+) and minimum duration (\d+) minutes is free Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task MinimumDuration(string resource, int slot, int minimum, string start, string end)
    {
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.SlotMinutes = slot;
            r.MinDurationMinutes = minimum;
        });
        _resource = resource;
    }

    [Given(@"^""([^""]+)"" with slot (\d+) and minimum duration (\d+) minutes is free Monday (\d\d:\d\d)–(\d\d:\d\d) and booked (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task MinimumDurationAndBooked(string resource, int slot, int minimum, string start, string end, string bookedStart, string bookedEnd)
    {
        await MinimumDuration(resource, slot, minimum, start, end);
        await BookAsync(resource, bookedStart, bookedEnd);
    }

    [Given(@"^""([^""]+)"" is free Monday (\d\d:\d\d)–(\d\d:\d\d) for ""(\w+)""$")]
    public async Task FreeFor(string resource, string start, string end, string userName)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        _resource = resource;
    }

    [When(@"^""(\w+)"" drags from (?:the slot )?(\d\d:\d\d) to (?:the slot )?(\d\d:\d\d)$")]
    public async Task Drags(string userName, string from, string to)
    {
        var page = await OpenAsUserAsync(userName);
        _dragStart = At(from);
        await PressAsync(page, from);
        await MoveToAsync(page, to);
        await page.Mouse.UpAsync();
    }

    [When(@"^""(\w+)"" selects (\d\d:\d\d)–(\d\d:\d\d) and releases$")]
    public async Task SelectsAndReleases(string userName, string start, string end)
    {
        var page = await OpenAsUserAsync(userName);
        var last = await SlotStartsAsync(Rows(page, _resource!), At(start), At(end));
        await Drags(userName, start, last[^1].ToString("HH:mm"));
    }

    [When(@"^""(\w+)"" clicks the slot (\d\d:\d\d)$")]
    public async Task ClicksSlot(string userName, string time)
    {
        var page = await OpenAsUserAsync(userName);
        await PressAsync(page, time);
        await page.Mouse.UpAsync();
    }

    [Given(@"^""([^""]+)"" with booking horizon (\d+) minutes( and minimum duration \d+ minutes|) is free all day and it is Monday (\d\d:\d\d)$")]
    public async Task FreeWithHorizon(string resource, int minutes, string minimum, string time)
    {
        var minDuration = minimum.Length == 0 ? (int?)null : int.Parse(minimum.Split(' ', StringSplitOptions.RemoveEmptyEntries)[3], CultureInfo.InvariantCulture);
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.BookingHorizonMinutes = minutes;
            r.MinDurationMinutes = minDuration;
        });
        driver.Server.SetLocal(At(time));
        _resource = resource;
    }

    [When(@"^""(\w+)"" clicks the slot (\d\d:\d\d) on (\w+) next week$")]
    public async Task ClicksSlotNextWeek(string userName, string time, string day)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        var date = At("00:00", Service.ServiceSteps.Offset(day) + 7);
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync(Url(date, "day"));
        await ExpectSelectableAsync(page);
        var box = (await Slot(Rows(page, _resource!), date + TimeSpan.Parse(time, CultureInfo.InvariantCulture)).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.UpAsync();
    }

    [When(@"^""(\w+)"" presses the slot (\d\d:\d\d)$")]
    public async Task PressesSlot(string userName, string time) => await PressAsync(await OpenAsUserAsync(userName), time);

    /// <summary>Rows of resources the user may not book have no slots; the click goes to the row at the time of 13:00 in another row.</summary>
    [When(@"^""(\w+)"" clicks a free slot of ""([^""]+)""$")]
    public async Task ClicksFreeSlot(string userName, string resource)
    {
        var page = await OpenAsUserAsync(userName);
        await Expect(Entries(Rows(page, resource))).ToHaveCountAsync(0);
        await ExpectSelectableAsync(page);
        var column = (await Slot(Rows(page, Prusa), At("13:00")).BoundingBoxAsync())!;
        var row = (await Rows(page, resource).Locator(".cal-track").BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(column.X + (column.Width / 2), row.Y + (row.Height / 2));
        await page.Mouse.DownAsync();
        await page.Mouse.UpAsync();
    }

    [Then(@"^the booking page opens with ""([^""]+)"", Monday( next week|) (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookingPageOpens(string resource, string week, string start, string end)
    {
        var offset = week.Length == 0 ? 0 : 7;
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(BookUrl(resource, start, end, offset)) + "$"));
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Period(At(start, offset), At(end, offset)), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^the selection ends at (\d\d:\d\d)$")]
    public async Task SelectionEnds(string end) =>
        await Expect(await driver.PageAsync()).ToHaveURLAsync(new Regex(Regex.Escape(BookUrl(_resource!, _dragStart!.Value.ToString("HH:mm"), end)) + "$"));

    [Then(@"^the slots ((?:\d\d:\d\d(?:, | and )?)+) are marked as selected$")]
    public async Task SlotsSelected(string list)
    {
        var rows = Rows(await driver.PageAsync(), _resource!);
        var times = Regex.Matches(list, @"\d\d:\d\d").Select(m => At(m.Value).ToString("yyyy-MM-ddTHH:mm")).ToArray();
        await Expect(rows.Locator(".cal-slot.selected")).ToHaveCountAsync(times.Length);
        foreach (var time in times)
        {
            await Expect(rows.Locator($".cal-slot.selected[data-start='{time}']")).ToHaveCountAsync(1);
        }

        await (await driver.PageAsync()).Mouse.UpAsync();
    }

    /// <summary>
    /// The press steps wait until the selection script is attached, so "nothing" means the rule held. A selection would open the booking
    /// page; after a second the calendar is still shown without selected slots.
    /// </summary>
    [Then(@"^nothing is selected$")]
    public async Task NothingSelected()
    {
        var page = await driver.PageAsync();
        await ExpectSelectableAsync(page);
        await page.WaitForTimeoutAsync(1000);
        await Expect(page).ToHaveURLAsync(new Regex("/calendar\\?"));
        await Expect(page.Locator(".cal-slot.selected")).ToHaveCountAsync(0);
    }

    [Then(@"^`/book\?resource=\{id\}&start=…T(\d\d:\d\d)&end=…T(\d\d:\d\d)` opens$")]
    public async Task BookUrlOpens(string start, string end) =>
        await Expect(await driver.PageAsync()).ToHaveURLAsync(new Regex(Regex.Escape(BookUrl(_resource!, start, end)) + "$"));

    /// <summary>
    /// "Laser cutter" uses "Lab" (12:00–18:00) and, for the user's role, "Evening" (18:00–20:00), with end rule "within opening hours";
    /// the user presses 17:30 and moves to 18:00, so the selection 17:30–18:30 spans both.
    /// </summary>
    [Given(@"^""(\w+)"" selects free slots that span windows of two different opening hours of ""([^""]+)""$")]
    public async Task SelectsAcrossSchedules(string userName, string resource)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        var evening = new OpeningHoursSchedule { Name = "Evening" };
        evening.WeeklyWindows.Add(Window(DayOfWeek.Monday, "18:00", "20:00"));
        var eveningId = await driver.CreateScheduleAsync(evening);
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.EndRule = EndRule.WithinOpeningHours;
            r.OwnRoleSchedules = [new ResourceRoleSchedule { RoleId = driver.UserRoleId(userName), ScheduleId = eveningId }];
        });
        _resource = resource;
        var page = await OpenAsUserAsync(userName);
        await PressAsync(page, "17:30");
        await MoveToAsync(page, "18:00");
        await Expect(Rows(page, resource).Locator(".cal-slot.selected")).ToHaveCountAsync(2);
    }

    [When(@"^""(\w+)"" releases$")]
    public async Task Releases(string userName) => await (await driver.PageAsync()).Mouse.UpAsync();

    [Then(@"^the calendar stays open and says that the time cannot be booked$")]
    public async Task NotBookable()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.StatusMessages(page, "calendar")).ToContainTextAsync(driver.Text("Calendar_NotBookable", Interval("17:30", "18:30")));
        await Expect(page).ToHaveURLAsync(new Regex("/calendar\\?"));
    }

    // --- Live updates ---

    [Given(@"^""(\w+)"" has the calendar of Monday open$")]
    public async Task CalendarOpen(string userName)
    {
        await driver.CreateResourceAsync(Laser);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await UserOpensMonday(userName);
        await Expect(Rows(await driver.PageAsync(), Laser)).ToHaveCountAsync(1);
        _resource = Laser;
    }

    [When(@"^""(\w+)"" books ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task OtherBooks(string userName, string resource, string start, string end)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.BookAsync(userName, resource, At(start), At(end));
    }

    [Then(@"^""(\w+)"" sees ""Booked (\d\d:\d\d)–(\d\d:\d\d)"" in the row of ""([^""]+)"" within a few seconds$")]
    public async Task SeesBooking(string userName, string start, string end, string resource) =>
        await Expect(Entries(Rows(await driver.PageAsync(), resource)))
            .ToHaveTextAsync($"{driver.Text("Calendar_Booked")} {Interval(start, end)}", new() { Timeout = 10_000 });

    [Given(@"^""(\w+)"" has today's calendar open at (\d\d:\d\d)$")]
    public async Task OpenAt(string userName, string time)
    {
        await driver.CreateResourceAsync(Laser);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        driver.Server.SetLocal(At(time));
        await UserOpensMonday(userName);
        _resource = Laser;
        await Expect(Slot(Rows(await driver.PageAsync(), Laser), At(time))).ToHaveClassAsync(new Regex(@"\bfree\b"));
    }

    [When(@"^it is (\d\d:\d\d)$")]
    public void ItIs(string time) => driver.Server.SetLocal(At(time));

    /// <summary>Nothing changes, so only the refresh once a minute shows the new time; the step waits for it.</summary>
    [Then(@"^the slot (\d\d:\d\d)–(\d\d:\d\d) is marked as past and can no longer be selected$")]
    public async Task SlotPast(string start, string end)
    {
        var row = Rows(await driver.PageAsync(), _resource!);
        await Expect(Slot(row, At(start))).Not.ToHaveClassAsync(new Regex(@"\bfree\b"), new() { Timeout = 75_000 });
        await Expect(Slot(row, At(end))).ToHaveClassAsync(new Regex(@"\bfree\b"));
        // The past mark now reaches the end of the slot; before, it ended at the slot's start.
        var past = (await row.Locator(".cal-past").BoundingBoxAsync())!;
        var next = (await Slot(row, At(end)).BoundingBoxAsync())!;
        Assert.True(past.X + past.Width >= next.X - 1, $"The past mark ends at {past.X + past.Width}, the slot {end} starts at {next.X}.");
    }

    // --- Remembered view ---

    [Given(@"^a browser window (\d+) CSS pixels wide without a stored view$")]
    public async Task BrowserWidth(int width)
    {
        await driver.CreateResourceAsync(Laser);
        await (await driver.PageAsync()).SetViewportSizeAsync(width, 900);
    }

    [Then(@"^the week view is shown and the URL contains `view=week`$")]
    public async Task WeekViewWithUrl()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("view=week"));
        await Expect(page.GetByTestId("calendar-day").First).ToBeVisibleAsync();
    }

    [Then(@"^the day view is shown$")]
    public async Task DayView()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("view=day"));
        await Expect(page.GetByTestId("calendar")).ToBeVisibleAsync();
        await Expect(page.GetByTestId("calendar-day")).ToHaveCountAsync(0);
    }

    [Given(@"^the user selected ""Day"" on a wide screen$")]
    public async Task SelectedDay()
    {
        await driver.CreateResourceAsync(Laser);
        await driver.ActAsync();
        var page = await driver.GotoAsync("/calendar");
        await Expect(page).ToHaveURLAsync(new Regex("view=week"));
        await page.GetByTestId("calendar-view").GetByText(driver.Text("Calendar_Day"), new() { Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("view=day"));
    }

    /// <summary>Two full page loads in the same browser context: same device storage, nothing of the earlier page in memory.</summary>
    [When(@"^the user opens `/calendar` again later on the same device$")]
    public async Task OpensAgain()
    {
        await driver.GotoAsync("/");
        await driver.GotoAsync("/calendar");
    }

    [Given(@"^the stored view is ""(\w+)""$")]
    public async Task StoredView(string view)
    {
        await driver.CreateResourceAsync(Laser);
        await driver.ActAsync();
        var page = await driver.GotoAsync("/calendar");
        await page.EvaluateAsync("([key, value]) => localStorage.setItem(key, value)", new[] { ViewKey, view.ToLowerInvariant() });
    }

    [When(@"^the user opens a link with `view=week`$")]
    public async Task OpensWeekLink() => await driver.GotoAsync(Url(driver.Day(0, 0), "week"));

    [Then(@"^the week view is shown and the stored view stays ""(\w+)""$")]
    public async Task WeekShownStoredStays(string view)
    {
        await WeekViewWithUrl();
        Assert.Equal(view.ToLowerInvariant(), await (await driver.PageAsync()).EvaluateAsync<string>("key => localStorage.getItem(key)", ViewKey));
    }

    // --- Related entries and legend ---

    [Given(@"^""(\w+)"" booked ""([^""]+)"" Monday (\d\d:\d\d) to Tuesday (\d\d:\d\d) and ""(\w+)"" booked it Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedOverTwoDays(string userName, string resource, string start, string end, string other, string otherStart,
        string otherEnd)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.EndRule = EndRule.EndMayExceed);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.CreateUserAsync(other, [Permissions.BookResources], act: false);
        await driver.BookAsync(userName, resource, At(start), At(end, 1));
        await driver.BookAsync(other, resource, At(otherStart), At(otherEnd));
        _resource = resource;
    }

    [When(@"^the user opens the week view$")]
    public async Task UserOpensWeek() => await OpenAsync(driver.Day(0, 0), "week");

    /// <summary>The entries on Monday of the booking that continues on Tuesday, and the other entries on Monday.</summary>
    private async Task<(ILocator Related, ILocator Others)> TwoDayEntriesAsync()
    {
        var grids = (await driver.PageAsync()).Locator(".cal-scroll");
        await Expect(Entries(grids.Nth(1))).ToHaveCountAsync(1);
        var key = await Entries(grids.Nth(1)).GetAttributeAsync("data-key");
        var monday = Entries(grids.Nth(0));
        await Expect(monday).ToHaveCountAsync(2);
        return (grids.Locator($".cal-entry[data-key='{key}']"), monday.Locator($":scope:not([data-key='{key}'])"));
    }

    [When(@"^the user points at the booking on Monday$")]
    public async Task PointAtMonday()
    {
        var page = await driver.PageAsync();
        await ExpectSelectableAsync(page);
        var (related, _) = await TwoDayEntriesAsync();
        await related.First.HoverAsync();
    }

    [Then(@"^the booking is highlighted on Monday and Tuesday$")]
    public async Task HighlightedTwoDays()
    {
        var (related, _) = await TwoDayEntriesAsync();
        await Expect(related).ToHaveCountAsync(2);
        await Expect(related.Nth(0)).ToHaveClassAsync(new Regex(@"\bcal-related\b"));
        await Expect(related.Nth(1)).ToHaveClassAsync(new Regex(@"\bcal-related\b"));
    }

    [Then(@"^no other entry is highlighted$")]
    public async Task NoOtherHighlighted()
    {
        var (_, others) = await TwoDayEntriesAsync();
        await Expect(others).ToHaveCountAsync(1);
        await Expect(others).Not.ToHaveClassAsync(new Regex(@"\bcal-related\b"));
    }

    [Given(@"^""(\w+)"" booked ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) and ""(\w+)"" booked it (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task TwoUsersBooked(string first, string resource, string start1, string end1, string second, string start2, string end2)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(first, [Permissions.BookResources], act: false);
        await driver.CreateUserAsync(second, [Permissions.BookResources], act: false);
        await driver.BookAsync(first, resource, At(start1), At(end1));
        await driver.BookAsync(second, resource, At(start2), At(end2));
        _resource = resource;
    }

    [Given(@"^the event ""([^""]+)"" uses ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) and ""([^""]+)"" is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task EventAndBlocked(string name, string resource, string start, string end, string blocked, string blockStart,
        string blockEnd, string reason)
    {
        await EventAsync(new EventValues(name, resource, start, end, "asmith", "jdoe"), registration: false, manager: null, blocks: null);
        await Blocked(blocked, blockStart, blockEnd, reason);
    }

    [Then(@"^the legend shows ""([^""]+)"" and ""([^""]+)""$")]
    public async Task LegendShows(string first, string second)
    {
        var legend = (await driver.PageAsync()).GetByTestId("calendar-legend").Locator(".cal-legend");
        await Expect(legend.Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(first) + "$") })).ToHaveCountAsync(1);
        await Expect(legend.Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(second) + "$") })).ToHaveCountAsync(1);
    }

    [Then(@"^the legend does not show ""([^""]+)"" or ""([^""]+)""$")]
    public async Task LegendDoesNotShow(string first, string second)
    {
        var legend = (await driver.PageAsync()).GetByTestId("calendar-legend").Locator(".cal-legend");
        await Expect(legend).Not.ToHaveCountAsync(0);
        await Expect(legend.Filter(new() { HasTextRegex = new Regex("^(" + Regex.Escape(first) + "|" + Regex.Escape(second) + ")$") }))
            .ToHaveCountAsync(0);
    }

    // --- Events ---

    /// <summary>"Laser cutter" opens Monday 08:00–18:00 here, so the event's booking lies within the opening hours.</summary>
    [Given(@"^the event ""([^""]+)"" uses ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) with responsible ""(\w+)"", has registration off, and ""(\w+)"" holds neither ""View bookings"" nor ""Manage events""$")]
    public async Task EventRegistrationOff(string name, string resource, string start, string end, string responsible, string viewer) =>
        await EventAsync(new EventValues(name, resource, start, end, responsible, viewer), registration: false, manager: null, blocks: null);

    /// <summary>"The same event" is the one of "Event without registration".</summary>
    [Given(@"^the same event with registration on for all signed-in users$")]
    public Task EventRegistrationOn() => EventAsync(SameEvent, registration: true, manager: null, blocks: null);

    [Given(@"^the same event and ""(\w+)"" holds ""Manage events""$")]
    public Task EventWithManager(string userName) => EventAsync(SameEvent, registration: false, manager: userName, blocks: null);

    [Given(@"^the event also blocks ""([^""]+)""$")]
    public Task EventBlocks(string resource) => EventAsync(SameEvent, registration: false, manager: null, blocks: resource);

    [Then(@"^""(?!Booked )([^""]+) (\d\d:\d\d)–(\d\d:\d\d)"" is shown without ""(\w+)"" and without a link$")]
    public async Task EventWithoutLink(string name, string start, string end, string responsible)
    {
        var entry = Entries(Rows(await driver.PageAsync(), _resource!));
        await Expect(entry).ToHaveTextAsync($"{name} {Interval(start, end)}");
        await Expect(entry).Not.ToContainTextAsync(responsible);
        await Expect(entry).ToHaveJSPropertyAsync("tagName", "DIV");
    }

    [Then(@"^the event page of ""([^""]+)"" opens with ""Register""$")]
    public async Task EventPageWithRegister(string name)
    {
        await EventPageOpens(name);
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = driver.Text("Registration_Register") })).ToBeVisibleAsync();
    }

    [Then(@"^the event page of ""([^""]+)"" opens$")]
    public async Task EventPageOpens(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex($@"/events/{_eventId}\?returnUrl=calendar"));
        await Expect(page.GetByText(name, new() { Exact = true }).First).ToBeVisibleAsync();
    }

    [Then(@"^the row ""([^""]+)"" shows ""([^""]+)"" as blocked$")]
    public async Task RowShowsBlocked(string resource, string name)
    {
        var entry = Entries(Rows(await driver.PageAsync(), resource));
        await Expect(entry).ToHaveTextAsync(new Regex("^" + Regex.Escape(name) + " "));
        await Expect(entry).ToHaveClassAsync(new Regex(@"\bcal-blocked\b"));
    }

    // --- Coloured opening hours ---

    /// <summary>"Laser cutter" uses the coloured "Lab", so the legend is shown and the check that "Building" is missing means something.</summary>
    [Given(@"^""([^""]+)"" uses only ""([^""]+)"" without a colour$")]
    public async Task UncolouredSchedule(string resource, string name)
    {
        var lab = new OpeningHoursSchedule { Name = "Lab", Color = ScheduleColor.Green };
        lab.WeeklyWindows.Add(Window(DayOfWeek.Monday, "12:00", "18:00"));
        var labId = await driver.CreateScheduleAsync(lab);
        await driver.CreateResourceAsync(Laser, configure: r => r.DefaultScheduleId = labId);
        await ResourceWithHoursAsync(resource, DayOfWeek.Monday, "12:00", "18:00", scheduleName: name);
        _resource = resource;
    }

    [Given(@"^""([^""]+)"" uses ""([^""]+)"" \((\w+), Monday (\d\d:\d\d)–(\d\d:\d\d)\) and, for role ""([^""]+)"", ""([^""]+)"" \((\w+), Monday (\d\d:\d\d)–(\d\d:\d\d)\)$")]
    public async Task TwoColouredSchedules(string resource, string name, string colour, string start, string end, string role, string roleName,
        string roleColour, string roleStart, string roleEnd)
    {
        var schedule = new OpeningHoursSchedule { Name = name, Color = Enum.Parse<ScheduleColor>(colour, ignoreCase: true) };
        schedule.WeeklyWindows.Add(Window(DayOfWeek.Monday, start, end));
        var scheduleId = await driver.CreateScheduleAsync(schedule);
        var roleSchedule = new OpeningHoursSchedule { Name = roleName, Color = Enum.Parse<ScheduleColor>(roleColour, ignoreCase: true) };
        roleSchedule.WeeklyWindows.Add(Window(DayOfWeek.Monday, roleStart, roleEnd));
        var roleScheduleId = await driver.CreateScheduleAsync(roleSchedule);
        await driver.CreateRoleAsync(role, [Permissions.BookResources]);
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.DefaultScheduleId = scheduleId;
            r.OwnRoleSchedules = [new ResourceRoleSchedule { RoleId = driver.RoleId(role), ScheduleId = roleScheduleId }];
        });
        _resource = resource;
    }

    /// <summary>The user holds "Book resources" but is not a member of <paramref name="role"/>.</summary>
    [When(@"^""(\w+)"" without role ""([^""]+)"" opens Monday$")]
    public async Task UserWithoutRoleOpensMonday(string userName, string role)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await UserOpensMonday(userName);
    }

    [Then(@"^the row ""([^""]+)"" is marked (\w+) (\d\d:\d\d)–(\d\d:\d\d) and (\w+) (\d\d:\d\d)–(\d\d:\d\d), the legend shows ""([^""]+)"" and ""([^""]+)"", and the slot (\d\d:\d\d) names ""([^""]+)""$")]
    public async Task ColouredRow(string resource, string first, string firstStart, string firstEnd, string second, string secondStart,
        string secondEnd, string legendFirst, string legendSecond, string slot, string slotName)
    {
        var page = await driver.PageAsync();
        var row = Rows(page, resource);
        await Expect(row.Locator(".cal-open")).ToHaveCountAsync(2);
        await Expect(Open(row, first, firstStart, firstEnd)).ToHaveCountAsync(1);
        await Expect(Open(row, second, secondStart, secondEnd)).ToHaveCountAsync(1);
        var legend = page.GetByTestId("calendar-legend").Locator(".cal-legend");
        await Expect(legend).ToHaveTextAsync([legendFirst, legendSecond]);
        await Expect(Slot(row, At(slot))).ToHaveAttributeAsync("title", slotName);
    }

    /// <summary>The marked open window of <paramref name="row"/> in <paramref name="colour"/> from <paramref name="start"/> to <paramref name="end"/>.</summary>
    private ILocator Open(ILocator row, string colour, string start, string end) =>
        row.Locator($".cal-open.oh-{colour.ToLowerInvariant()}[data-start='{At(start):yyyy-MM-ddTHH:mm}'][data-end='{At(end):yyyy-MM-ddTHH:mm}']");

    [When(@"^the user opens the calendar$")]
    public async Task UserOpensCalendar() => await OpenAsync(driver.Day(0, 0), "day");

    [Then(@"^no opening hours are marked for ""([^""]+)"" and ""([^""]+)"" is not in the legend$")]
    public async Task NoMarks(string resource, string name)
    {
        var page = await driver.PageAsync();
        await Expect(Rows(page, Laser).Locator(".cal-open")).ToHaveCountAsync(1);
        await Expect(Rows(page, resource).Locator(".cal-open")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("calendar-legend")).ToHaveTextAsync("Lab");
        await Expect(page.GetByTestId("calendar-legend")).Not.ToContainTextAsync(name);
    }

    // --- Helpers ---

    private sealed record EventValues(string Name, string Resource, string Start, string End, string Responsible, string Viewer);

    /// <summary>The event of "Event without registration", which the other event scenarios call "the same event".</summary>
    private static readonly EventValues SameEvent = new(Event, Laser, "09:45", "11:15", "assistant", "jdoe");

    /// <summary>The resources open Monday 08:00–18:00 here, so the event's booking lies within the opening hours.</summary>
    private async Task EventAsync(EventValues values, bool registration, string? manager, string? blocks)
    {
        var hours = new OpeningHoursSchedule { Name = "Long day" };
        hours.WeeklyWindows.Add(Window(DayOfWeek.Monday, "08:00", "18:00"));
        var scheduleId = await driver.CreateScheduleAsync(hours);
        await driver.CreateResourceAsync(values.Resource, configure: r => r.DefaultScheduleId = scheduleId);
        List<EventResourceInput> resources = [new(driver.Resource(values.Resource), EventResourceMode.Use, null)];
        if (blocks is not null)
        {
            await driver.CreateResourceAsync(blocks, configure: r => r.DefaultScheduleId = scheduleId);
            resources.Add(new(driver.Resource(blocks), EventResourceMode.Block, null));
        }

        await driver.CreateUserAsync(values.Responsible, [Permissions.BookResources], act: false);
        if (manager is null || manager != values.Viewer)
        {
            await driver.CreateUserAsync(values.Viewer, [Permissions.BookResources], act: false);
        }

        if (manager is not null)
        {
            if (!driver.HasUser(manager))
            {
                await driver.CreateUserAsync(manager, [Permissions.BookResources, Permissions.ManageEvents], act: false);
            }
            else
            {
                await driver.CreateRoleAsync("Event managers", [Permissions.ManageEvents], manager);
            }
        }

        _eventId = await driver.CreateEventAsync(new EventInput(values.Name, null, At(values.Start), At(values.End), null, null,
            driver.User(values.Responsible).Id, resources, registration ? new EventRegistrationInput(true) : null));
        _resource = values.Resource;
    }

    private DateTime At(string time, int offset = 0) => driver.Day(offset, 0) + TimeSpan.Parse(time, CultureInfo.InvariantCulture);

    private string Interval(string start, string end) => $"{At(start).ToString("t", driver.Culture)}–{At(end).ToString("t", driver.Culture)}";

    /// <summary>The day of the app's week with the same distance from its Monday as <paramref name="date"/> from 2 March 2026.</summary>
    private DateTime Mapped(DateTime date) => driver.Day((date - SpecMonday).Days, 0);

    private DateTime Mapped(string date) => Mapped(DateTime.ParseExact(date, "d MMMM yyyy", CultureInfo.GetCultureInfo("en-US")));

    private static string Url(DateTime date, string view) => $"/calendar?date={date:yyyy-MM-dd}&view={view}";

    private string BookUrl(string resource, string start, string end, int offset = 0) =>
        $"/book?resource={driver.Resource(resource)}&start={At(start, offset):yyyy-MM-ddTHH:mm}&end={At(end, offset):yyyy-MM-ddTHH:mm}";

    /// <summary>Opens the calendar of <paramref name="date"/> as the acting user.</summary>
    private async Task<IPage> OpenAsync(DateTime date, string view)
    {
        await driver.ActAsync();
        return await driver.GotoAsync(Url(date, view));
    }

    private async Task<IPage> OpenAsUserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        await UserOpensMonday(userName);
        return await driver.PageAsync();
    }

    private async Task ExpectDayShownAsync(DateTime date)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex($"date={date:yyyy-MM-dd}"));
        await Expect(page.GetByText(date.ToString("D", driver.Culture), new() { Exact = true })).ToBeVisibleAsync();
    }

    private ILocator Rows(IPage page, string resource) => Rows(page.Locator("body"), resource);

    private ILocator Rows(ILocator scope, string resource) => scope.Locator($"[data-testid=calendar-row][data-resource='{driver.Resource(resource)}']");

    private static ILocator Entries(ILocator scope) => scope.GetByTestId("calendar-entry");

    private static ILocator Entries(IPage page) => page.GetByTestId("calendar-entry");

    private static ILocator Slot(ILocator row, DateTime at) => row.Locator($".cal-slot[data-start='{at:yyyy-MM-ddTHH:mm}']");

    /// <summary>The slot before the one at <paramref name="at"/>, whatever the resource's slot length.</summary>
    private static ILocator SlotBefore(ILocator row, DateTime at) => Slot(row, at).Locator("xpath=preceding-sibling::*[contains(@class, 'cal-slot')][1]");

    /// <summary>Starts of the slots of <paramref name="row"/> from <paramref name="from"/> up to before <paramref name="until"/>.</summary>
    private static async Task<List<DateTime>> SlotStartsAsync(ILocator row, DateTime from, DateTime until)
    {
        await Expect(row.Locator(".cal-slot").First).ToBeAttachedAsync();
        var starts = await row.Locator(".cal-slot").EvaluateAllAsync<string[]>("slots => slots.map(s => s.dataset.start)");
        return starts.Select(s => DateTime.ParseExact(s, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)).Where(s => s >= from && s < until).ToList();
    }

    /// <summary>The selection script has attached its listeners to the grid.</summary>
    private static async Task ExpectSelectableAsync(IPage page) =>
        await Expect(page.GetByTestId("calendar")).ToHaveAttributeAsync("data-selectable", "");

    private async Task ExpectFreeRowAsync(ILocator row, string name)
    {
        await Expect(row.Locator(".cal-name")).ToHaveTextAsync(name);
        await Expect(Entries(row)).ToHaveCountAsync(0);
    }

    private async Task PressAsync(IPage page, string time)
    {
        await ExpectSelectableAsync(page);
        var box = (await Slot(Rows(page, _resource!), At(time)).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2));
        await page.Mouse.DownAsync();
    }

    private async Task MoveToAsync(IPage page, string time)
    {
        var box = (await Slot(Rows(page, _resource!), At(time)).BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height / 2), new() { Steps = 5 });
    }

    private async Task InstancesAsync(string resource, int instances)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.Instances = instances);
        _resource = resource;
    }

    private async Task<int> BookAsync(string resource, string start, string end)
    {
        if (!driver.HasUser("bsmith"))
        {
            await driver.CreateUserAsync("bsmith", [Permissions.BookResources], act: false);
        }

        return await driver.BookAsync("bsmith", resource, At(start), At(end));
    }

    private async Task ResourceInGroupAsync(string name, string group)
    {
        var groupId = await driver.GroupAsync(group);
        await driver.CreateResourceAsync(name, configure: r => r.GroupId = groupId);
    }

    private async Task ResourceWithHoursAsync(string name, DayOfWeek day, string start, string end, Action<Resource>? configure = null,
        string? scheduleName = null)
    {
        var schedule = new OpeningHoursSchedule { Name = scheduleName ?? $"{name} hours" };
        schedule.WeeklyWindows.Add(Window(day, start, end));
        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(name, configure: r =>
        {
            r.DefaultScheduleId = scheduleId;
            configure?.Invoke(r);
        });
    }

    private static WeeklyTimeWindow Window(DayOfWeek day, string start, string end) => new()
    {
        DayOfWeek = day,
        StartMinute = (int)TimeSpan.Parse(start, CultureInfo.InvariantCulture).TotalMinutes,
        EndMinute = (int)TimeSpan.Parse(end, CultureInfo.InvariantCulture).TotalMinutes,
    };

    /// <summary>Left and width in percent from a style like "left: 25%; width: 10%".</summary>
    private static (double Left, double Width) Position(string? style)
    {
        var match = Regex.Match(style ?? "", @"left:\s*([\d.]+)%?;\s*width:\s*([\d.]+)%");
        Assert.True(match.Success, $"No position in \"{style}\".");
        return (double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
    }
}
