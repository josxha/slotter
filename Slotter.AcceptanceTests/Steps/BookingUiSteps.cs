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

/// <summary>
/// Booking page, edit form, details page and bookings list. "Monday" is the app's today; resources open Monday–Friday 12:00–18:00 unless
/// a step says otherwise. Links in the spec name a fixed Monday; steps open them for the app's Monday instead.
/// </summary>
[Binding]
[Scope(Feature = "booking-ui")]
public sealed class BookingUiSteps(SlotterDriver driver, ScenarioContext scenario)
{
    private const string Laser = "Laser cutter";
    private const string Prusa = "Prusa MK4";
    private const string Printing = "3D printing";
    private const string Member = "member1";
    private string? _resource;
    private int? _bookingId;
    private bool? _hintBeforeChoice;
    private bool? _resourcesBeforeChoice;

    /// <summary>Scenarios whose Given steps imply data that only opening the page shows.</summary>
    [BeforeScenario]
    public void ArrangeOnOpen() =>
        driver.BeforeOpen = async path =>
        {
            if (path.StartsWith("/book?resource=3"))
            {
                await ResourceWithId3Async(Laser);
            }
            else if (path == "/bookings" && scenario.ScenarioInfo.Title == "No tab for bookings made for others")
            {
                // One booking for "assistant" by the administrator, one for "jdoe" by "assistant".
                await driver.CreateResourceAsync(Prusa);
                await driver.CreateResourceAsync(Laser);
                await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
                await driver.BookAsync("assistant", [Prusa], At("13:00"), At("14:00"), bookedBy: SlotterDriver.AdminName);
                await driver.BookAsync("jdoe", [Laser], At("13:00"), At("14:00"), bookedBy: "assistant");
            }
        };

    [Given(@"^""([^""]+)"" in group ""([^""]+)"" and ""([^""]+)"" in group ""([^""]+)""$")]
    public async Task ResourcesInGroups(string first, string firstGroup, string second, string secondGroup)
    {
        await ResourceAsync(first, firstGroup);
        await ResourceAsync(second, secondGroup);
    }

    [When(@"^the user selects the group ""([^""]+)""$")]
    public async Task SelectGroup(string group) => await ClickGroupAsync(await CurrentOrOpenBookAsync(), group);

    [Then(@"^only ""([^""]+)"" is shown$")]
    public async Task OnlyShown(string name)
    {
        var chips = (await driver.PageAsync()).GetByTestId("resource-chips").Locator(".mud-chip");
        await Expect(chips).ToHaveTextAsync([name]);
    }

    [Given(@"^value ""([^""]+)"" is restricted to a role of ""(\w+)"" that ""(\w+)"" does not have$")]
    public async Task RestrictedValue(string value, string owner, string staff)
    {
        await driver.CreateUserAsync(owner, [Permissions.BookResources], act: false);
        // Staff find other users' bookings through "View bookings".
        await driver.CreateUserAsync(staff, [Permissions.BookResources, Permissions.BookForOthers, Permissions.ViewBookings], act: false);
        var optionId = await driver.OptionAsync("Material",
            new ResourceOptionValue { Name = "PLA", PriceMode = PriceMode.Adds },
            new ResourceOptionValue { Name = value, PriceMode = PriceMode.Adds, UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = driver.UserRoleId(owner) }] });
        await driver.CreateResourceAsync(Prusa, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = optionId }]);
    }

    [When(@"^""(\w+)"" edits a booking of ""(\w+)"" for ""([^""]+)""$")]
    public async Task EditsBookingOf(string staff, string owner, string resource)
    {
        _bookingId = await driver.BookAsync(owner, resource, At("13:00"), At("14:00"));
        await driver.SignInAsync(staff);
        await driver.GotoAsync($"/bookings/{_bookingId}/edit");
    }

    [Then(@"^""([^""]+)"" is offered for ""([^""]+)""$")]
    public async Task ValueOffered(string value, string option)
    {
        var page = await driver.PageAsync();
        await OpenSelectAsync(page, option);
        await Expect(page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^" + Regex.Escape(value) + @"\b") })).ToBeVisibleAsync();
    }

    [Then(@"^the resource with id (\d+) is selected$")]
    public async Task ResourceSelected(int id)
    {
        var name = driver.ResourceNames.Single(n => driver.Resource(n) == id);
        await Expect(Chip(await driver.PageAsync(), name)).ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    [Given(@"^""([^""]+)"" with required option ""([^""]+)""$")]
    public async Task RequiredOption(string resource, string option)
    {
        var optionId = await driver.OptionAsync(option);
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = optionId, Required = true }]);
    }

    [When(@"^the user selects ""([^""]+)"" and a start time$")]
    public async Task SelectResourceAndStart(string resource)
    {
        var page = await OpenBookAsync();
        await ChooseAsync(page, [resource], 1, At("13:00"));
    }

    /// <summary>"Standard" and "Premium" are usable by all (see <see cref="SlotterDriver.OptionAsync(string)"/>).</summary>
    [Then(@"^the page shows a required selection ""([^""]+)"" with the values the user may use$")]
    public async Task RequiredSelection(string option)
    {
        var page = await driver.PageAsync();
        var select = page.Locator(".mud-select").Filter(new() { HasText = option }).First;
        await Expect(select.Locator("input").First).ToHaveAttributeAsync("required", "");
        await OpenSelectAsync(page, option);
        await Expect(page.GetByRole(AriaRole.Option)).ToHaveCountAsync(2);
        await Expect(page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^Standard") })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^Premium") })).ToBeVisibleAsync();
    }

    /// <summary>The user also has a booking of both resources Tuesday 13:00–14:00 for the edit form.</summary>
    [Given(@"^""([^""]+)"" with slot length (\d+) and ""([^""]+)"" with slot length (\d+) are selected$")]
    public async Task SlotLengths(string first, int firstSlot, string second, int secondSlot)
    {
        await driver.CreateResourceAsync(first, configure: r => r.SlotMinutes = firstSlot);
        await driver.CreateResourceAsync(second, configure: r => r.SlotMinutes = secondSlot);
        var page = await OpenBookAsync();
        _bookingId = await driver.BookAsync(driver.Actor!, [first, second], At("13:00", 1), At("14:00", 1));
        await SelectChipAsync(page, first);
        await SelectChipAsync(page, second);
    }

    [When(@"^the user opens the start times \(booking page\) or the start selection \(edit form\)$")]
    public async Task OpenStartTimes()
    {
        var page = await driver.PageAsync();
        await DurationAsync(page, 1);
        await DayAsync(page, At("00:00"));
    }

    /// <summary>Checks the booking page, then the start selection of the edit form.</summary>
    [Then(@"^only times on both grids \(every (\d+) minutes\) are offered$")]
    public async Task OnlyGridTimes(int grid)
    {
        var page = await driver.PageAsync();
        // 12:00–17:00 on the 30-minute grid for 1 hour within 12:00–18:00.
        var expected = Enumerable.Range(0, (5 * 60 / grid) + 1).Select(i => Time(At("12:00").AddMinutes(i * grid)) + "–").ToList();
        await Expect(StartButtons(page)).ToHaveCountAsync(expected.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            await Expect(StartButtons(page).Nth(i)).ToHaveTextAsync(new Regex("^" + Regex.Escape(expected[i])));
        }

        // Staff change bookings; the administrator opens the edit form.
        await driver.ActAsAdministratorAsync();
        await driver.SignInAsync(SlotterDriver.AdminName);
        page = await driver.GotoAsync($"/bookings/{_bookingId}/edit");
        await OpenSelectAsync(page, driver.Text("Book_StartTime"));
        var options = page.GetByRole(AriaRole.Option);
        await Expect(options.First).ToBeVisibleAsync();
        foreach (var text in await options.AllInnerTextsAsync())
        {
            Assert.Equal(0, TimeSpan.Parse(text.Trim()).TotalMinutes % grid);
        }
    }

    /// <summary>Enters 1.5 hours first, so the day step shows, then 45 minutes.</summary>
    [When(@"^the user enters the duration$")]
    public async Task EnterDuration()
    {
        var page = await driver.PageAsync();
        await DurationFieldAsync(page, "1.5");
        await Expect(page.GetByTestId("day-picker")).ToBeVisibleAsync();
        await DurationFieldAsync(page, "0.75");
    }

    /// <summary>45 minutes hides the day step and shows the error; a multiple of the grid shows the day step again.</summary>
    [Then(@"^only multiples of (\d+) minutes are accepted$")]
    public async Task OnlyMultiples(int grid)
    {
        var page = await driver.PageAsync();
        var field = page.GetByLabel(driver.Text("Book_DurationHours"));
        Assert.NotEqual(0, 45 % grid);
        await Expect(page.GetByTestId("day-picker")).ToHaveCountAsync(0);
        await Expect(SlotterDriver.FieldError(page, field)).ToBeVisibleAsync();
        await DurationFieldAsync(page, (2 * grid / 60m).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await Expect(page.GetByTestId("day-picker")).ToBeVisibleAsync();
        await Expect(SlotterDriver.FieldError(page, field)).ToHaveCountAsync(0);
    }

    [Given(@"^attribute ""(\w+)"" of type `(\w+)`, required, with a link$")]
    public void Attribute(string key, string type)
    {
        driver.Configure("Bookings:Attributes:0:Key", key);
        driver.Configure("Bookings:Attributes:0:Label", "I accept the terms of use");
        driver.Configure("Bookings:Attributes:0:Type", type);
        driver.Configure("Bookings:Attributes:0:Required", "true");
        driver.Configure("Bookings:Attributes:0:Url", "https://example.org/terms");
    }

    /// <summary>Attributes are part of the details step, so the user chooses a resource and a time first.</summary>
    [When(@"^the user opens the page$")]
    public async Task OpensPage()
    {
        await driver.CreateResourceAsync(Prusa);
        await ChooseAsync(await OpenBookAsync(), [Prusa], 1, At("13:00"));
    }

    [Then(@"^an unchecked, required checkbox ""([^""]+)"" with the link is shown$")]
    public async Task TermsCheckbox(string label)
    {
        var page = await driver.PageAsync();
        var field = page.Locator(".mud-checkbox").Filter(new() { HasText = label });
        await Expect(field.GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
        await Expect(field.GetByRole(AriaRole.Link, new() { Name = label })).ToHaveAttributeAsync("href", "https://example.org/terms");
        await Expect(field).ToContainTextAsync("*");
    }

    [Given(@"^""([^""]+)"" is booked Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BookedMonday(string resource, string start, string end)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.BookAsync("jdoe", resource, At(start), At(end));
    }

    /// <summary>The other booking is Monday 16:00–17:00; the default user changes it with every permission.</summary>
    [When(@"^staff change another booking of ""([^""]+)"" to Monday (\d\d:\d\d)–(\d\d:\d\d) in the edit form$")]
    public async Task StaffChange(string resource, string start, string end)
    {
        await driver.CreateUserAsync("bsmith", [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync("bsmith", resource, At("16:00"), At("17:00"));
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/bookings/{_bookingId}/edit");
        await SelectTimeAsync(page, "Book_StartTime", start);
        await SelectTimeAsync(page, "Book_EndTime", end);
    }

    [Then(@"^the form shows ""([^""]+) is already booked (\d\d:\d\d)–(\d\d:\d\d)"" and the save button is disabled$")]
    public async Task ConflictShown(string resource, string start, string end)
    {
        var page = await driver.PageAsync();
        await Expect(page.Locator(".mud-alert").Filter(new() { HasText = resource })).ToContainTextAsync(
            new Regex(Regex.Escape(resource) + ".*" + Regex.Escape(Time(At(start))) + ".*" + Regex.Escape(Time(At(end)))));
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_SaveChange") })).ToBeDisabledAsync();
    }

    [Given(@"^the user selected ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task UserSelected(string resource, string start, string end)
    {
        await driver.CreateResourceAsync(resource);
        _resource = resource;
        var page = await OpenBookAsync();
        await ChooseAsync(page, [resource], (int)(At(end) - At(start)).TotalHours, At(start));
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToBeVisibleAsync();
    }

    [When(@"^another user books it first and the user saves$")]
    public async Task OtherBooksFirst()
    {
        await driver.CreateUserAsync("bsmith", [Permissions.BookResources], act: false);
        await driver.BookAsync("bsmith", _resource!, At("13:00"), At("14:00"));
        await (await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_Save"), Exact = true }).ClickAsync();
    }

    [Then(@"^Monday's start times are shown again without (\d\d:\d\d) and no error message is shown$")]
    public async Task StartTimesAgain(string taken)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(StartButton(page, At("12:00"))).ToBeVisibleAsync();
        await Expect(StartButton(page, At(taken))).ToHaveCountAsync(0);
        await Expect(page.Locator(".mud-alert-text-error, .mud-snackbar")).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(new Regex("/book$"));
    }

    /// <summary>The resource opens every day 08:00–20:00, so the booking yesterday (Sunday) is possible.</summary>
    [Given(@"^""(\w+)"" has bookings on Monday and Wednesday and one that ended yesterday$")]
    public async Task BookingsMondayWednesdayYesterday(string userName)
    {
        var schedule = new OpeningHoursSchedule { Name = "Every day" };
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 8 * 60, EndMinute = 20 * 60 });
        }

        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(Prusa, configure: r => r.DefaultScheduleId = scheduleId);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.BookAsync(userName, Prusa, At("13:00", 2), At("14:00", 2));
        await driver.BookAsync(userName, Prusa, At("13:00"), At("14:00"));
        await driver.BookAsync(userName, Prusa, At("13:00", -1), At("14:00", -1));
    }

    [Then(@"^the Monday and Wednesday bookings are listed in this order$")]
    public async Task MondayWednesdayListed()
    {
        var rows = MyRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(2);
        await Expect(rows.Nth(0)).ToContainTextAsync(driver.Period(At("13:00"), At("14:00")));
        await Expect(rows.Nth(1)).ToContainTextAsync(driver.Period(At("13:00", 2), At("14:00", 2)));
    }

    /// <summary>The bookings are arranged when the page opens (see <see cref="ArrangeOnOpen"/>).</summary>
    [Then(@"^only the bookings for ""(\w+)"" are listed and there is no view ""All bookings""$")]
    public async Task OnlyOwnListed(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(MyRows(page)).ToHaveCountAsync(1);
        await Expect(MyRows(page)).ToContainTextAsync(Prusa);
        await Expect(page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("MyBookings_All") })).ToHaveCountAsync(0);
        Assert.Equal("assistant", userName);
    }

    /// <summary>On Wednesday, so the default cancellation deadline has not passed.</summary>
    [Given(@"^""(\w+)"" opens the details of an own booking within the cancellation deadline$")]
    public async Task OpensOwnBooking(string userName)
    {
        await driver.CreateResourceAsync(Prusa);
        await driver.CreateUserAsync(userName, [Permissions.BookResources]);
        _bookingId = await driver.BookAsync(userName, Prusa, At("13:00", 2), At("14:00", 2));
        await driver.SignInAsync(userName);
        await driver.GotoAsync($"/bookings/{_bookingId}");
    }

    [Then(@"^""Cancel"" is shown and ""Edit"" is not$")]
    public async Task CancelNotEdit()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Text("Booking_Edit"), new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Given(@"^""(\w+)"" holds ""([^""]+)""; bookings exist for ""([^""]+)"" and ""([^""]+)""$")]
    public async Task ViewerAndBookings(string viewer, string permission, string first, string second)
    {
        await driver.CreateUserAsync(viewer, [SlotterDriver.Permission(permission)], act: false);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync(first);
        await driver.CreateResourceAsync(second);
        await driver.BookAsync("jdoe", first, At("13:00"), At("14:00"));
        await driver.BookAsync("jdoe", second, At("13:00"), At("14:00"));
    }

    [When(@"^""(\w+)"" filters by ""([^""]+)""$")]
    public async Task FiltersByResource(string userName, string resource)
    {
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/bookings");
        await page.GetByRole(AriaRole.Tab, new() { Name = driver.Text("MyBookings_All") }).ClickAsync();
        await Expect(AllRows(page)).ToHaveCountAsync(2);
        await OpenSelectAsync(page, driver.Text("Book_Resource"));
        await page.GetByRole(AriaRole.Option, new() { Name = resource, Exact = true }).ClickAsync();
    }

    [Then(@"^only bookings with ""([^""]+)"" are listed$")]
    public async Task OnlyWithResource(string resource)
    {
        var rows = AllRows(await driver.PageAsync());
        await Expect(rows).ToHaveCountAsync(1);
        await Expect(rows).ToContainTextAsync(resource);
    }

    /// <summary>The spec writes line breaks as "\n".</summary>
    [Given(@"^a history entry where the note changed from ""([^""]+)"" to ""([^""]+)""$")]
    public async Task NoteChanged(string before, string after)
    {
        await driver.CreateResourceAsync(Prusa);
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync("jdoe", [Prusa], At("13:00"), At("14:00"), note: before.Replace("\\n", "\n"));
        await driver.ChangeBookingNoteAsync(_bookingId.Value, after.Replace("\\n", "\n"));
    }

    [When(@"^the user selects the entry$")]
    public async Task SelectHistoryEntry()
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/bookings/{_bookingId}");
        await page.Locator(".mud-expand-panel-header")
            .Filter(new() { HasText = driver.Text("Booking_History_Changed", driver.Text("Booking_Field_Note")) }).ClickAsync();
    }

    [Then(@"^""− ([^""]+)"" is shown as removed, ""\+ ([^""]+)"" as added and ""([^""]+)"" plain$")]
    public async Task NoteDiff(string removed, string added, string plain)
    {
        var diff = (await driver.PageAsync()).Locator(".diff");
        await Expect(diff.Locator(".removed")).ToHaveTextAsync(new Regex("^−\\s+" + Regex.Escape(removed) + "$"));
        await Expect(diff.Locator(".added")).ToHaveTextAsync(new Regex("^\\+\\s+" + Regex.Escape(added) + "$"));
        await Expect(diff.Locator("div:not(.removed):not(.added)").Filter(new() { HasText = plain })).ToHaveTextAsync(new Regex("^\\s*" + Regex.Escape(plain) + "$"));
    }

    [Given(@"^""([^""]+)"" with 1 instance is booked Monday (\d\d:\d\d)–(\d\d:\d\d) and opening hours are Monday 12:00–18:00$")]
    public async Task FullyBooked(string resource, string start, string end)
    {
        await BookedMonday(resource, start, end);
        _resource = resource;
    }

    [When(@"^the user selects ""([^""]+)"" and (\d+) hours?$")]
    public async Task SelectResourceAndHours(string resource, int hours)
    {
        var page = await OpenBookAsync();
        await Chip(page, resource).ClickAsync();
        await DurationAsync(page, hours);
    }

    [Then(@"^Monday is disabled in the calendar$")]
    public async Task MondayDisabled()
    {
        var page = await driver.PageAsync();
        await Expect(DayButton(page, At("00:00"))).ToBeDisabledAsync();
        await Expect(DayButton(page, At("00:00", 1))).ToBeEnabledAsync();
    }

    [Given(@"^""([^""]+)"" \(slot (\d+), 1 instance\) opens Monday 12:00–18:00 with end rule ""within opening hours"" and is booked (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task SlotAndBooked(string resource, int slot, string start, string end)
    {
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.SlotMinutes = slot;
            r.EndRule = EndRule.WithinOpeningHours;
        });
        _resource = resource;
        await BookedMonday(resource, start, end);
    }

    [When(@"^the user selects (\d+) hours? and Monday$")]
    public async Task SelectHoursAndMonday(int hours)
    {
        var page = await OpenBookAsync();
        await Chip(page, _resource!).ClickAsync();
        await DurationAsync(page, hours);
        await DayAsync(page, At("00:00"));
    }

    [Then(@"^the start times are ((?:\d\d:\d\d(?:, | and )?)+)$")]
    public async Task StartTimesAre(string list)
    {
        var expected = Regex.Matches(list, @"\d\d:\d\d").Select(m => "^" + Regex.Escape(Time(At(m.Value)) + "–")).ToList();
        var buttons = StartButtons(await driver.PageAsync());
        await Expect(buttons).ToHaveCountAsync(expected.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            await Expect(buttons.Nth(i)).ToHaveTextAsync(new Regex(expected[i]));
        }
    }

    [Given(@"^""([^""]+)"" is booked Monday (\d\d:\d\d)–(\d\d:\d\d) and ""([^""]+)"" is free all day; both in ""([^""]+)"", slot (\d+), open 12:00–18:00$")]
    public async Task OneBookedOneFree(string booked, string start, string end, string free, string group, int slot)
    {
        await ResourceAsync(booked, group, r => r.SlotMinutes = slot);
        await ResourceAsync(free, group, r => r.SlotMinutes = slot);
        await BookedMonday(booked, start, end);
    }

    [When(@"^the user selects ""any"" of ""([^""]+)"", (\d+) hours? and Monday$")]
    public async Task SelectAnyHoursMonday(string group, int hours)
    {
        var page = await CurrentOrOpenBookAsync();
        await SelectAnyAsync(page, group);
        await DurationAsync(page, hours);
        await DayAsync(page, At("00:00"));
    }

    [Then(@"^(\d\d:\d\d) is offered$")]
    public async Task Offered(string time) => await Expect(StartButton(await driver.PageAsync(), At(time))).ToBeVisibleAsync();

    /// <summary>The running booking is arranged at 09:00; the clock then moves to 14:00.</summary>
    [Given(@"^a running booking of ""(\w+)"" (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task RunningBooking(string userName, string start, string end)
    {
        await driver.CreateResourceAsync(Prusa);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        _bookingId = await driver.BookAsync(userName, Prusa, At(start), At(end));
        driver.Server.SetLocal(At(start).AddHours(1));
    }

    [When(@"^""(\w+)"" sets the end to (\d\d:\d\d) in the edit form$")]
    public async Task SetsEnd(string staff, string end)
    {
        // Staff find other users' bookings through "View bookings".
        await driver.CreateUserAsync(staff, [Permissions.BookResources, Permissions.BookForOthers, Permissions.ViewBookings]);
        await driver.SignInAsync(staff);
        var page = await driver.GotoAsync($"/bookings/{_bookingId}/edit");
        await SelectTimeAsync(page, "Book_EndTime", end);
    }

    /// <summary>13:00–16:00 at 5.00 per hour.</summary>
    [Then(@"^the form shows the check result and the new price$")]
    public async Task CheckAndPrice()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Book_CheckOk"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.Locator("tr").Filter(new() { HasText = driver.Text("Booking_Field_Total") }).Last)
            .ToContainTextAsync(CurrencyFormat.Format(15m, "EUR"));
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_SaveChange") })).ToBeEnabledAsync();
    }

    [Given(@"^""Prusa MK4"", ""Prusa XL"" and ""Bambu X1"" in group ""([^""]+)""; ""(\w+)"" has access to ""Prusa MK4"" and ""Prusa XL"" only$")]
    public async Task GroupWithAccess(string group, string userName)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await ResourceAsync(Prusa, group, accessFor: [userName]);
        await ResourceAsync("Prusa XL", group, accessFor: [userName]);
        await ResourceAsync("Bambu X1", group, accessFor: []);
    }

    [When(@"^""(\w+)"" selects the group ""([^""]+)""$")]
    public async Task UserSelectsGroup(string userName, string group)
    {
        await driver.SignInAsync(userName);
        await ClickGroupAsync(await driver.GotoAsync("/book"), group);
    }

    [Then(@"^""any"" is offered together with ""([^""]+)"" and ""([^""]+)""$")]
    public async Task AnyOffered(string first, string second) =>
        await Expect((await driver.PageAsync()).GetByTestId("resource-chips").Locator(".mud-chip"))
            .ToHaveTextAsync([driver.Text("Book_Any"), first, second]);

    /// <summary>"Prusa MK4" and "Prusa XL" in group "3D printing".</summary>
    [Given(@"^""([^""]+)"" is selected$")]
    public async Task ResourceIsSelected(string resource)
    {
        await PrintersAsync();
        var page = await OpenBookAsync();
        await ClickGroupAsync(page, Printing);
        // The group adds the "any" chip; wait for it, so the click does not land while the chips render again.
        await Expect(Chip(page, driver.Text("Book_Any"))).ToBeVisibleAsync();
        await Chip(page, resource).ClickAsync();
        await Expect(Chip(page, resource)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        _resource = resource;
    }

    [When(@"^the user selects ""any"" of ""([^""]+)""$")]
    public async Task SelectAny(string group) => await SelectAnyAsync(await driver.PageAsync(), group);

    [Then(@"^""([^""]+)"" is no longer selected$")]
    public async Task NoLongerSelected(string resource)
    {
        var page = await driver.PageAsync();
        await Expect(Chip(page, driver.Text("Book_Any"))).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(Chip(page, resource)).Not.ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    [Given(@"^""any"" of ""([^""]+)"" is selected$")]
    public async Task AnyIsSelected(string group)
    {
        await PrintersAsync();
        var page = await OpenBookAsync();
        await SelectAnyAsync(page, group);
        await Expect(Chip(page, driver.Text("Book_Any"))).ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    [When(@"^the user selects ""([^""]+)""$")]
    public async Task SelectResource(string resource) => await Chip(await driver.PageAsync(), resource).ClickAsync();

    [Then(@"^""any"" of ""([^""]+)"" is no longer selected$")]
    public async Task AnyNoLongerSelected(string group)
    {
        var page = await driver.PageAsync();
        await Expect(Chip(page, Prusa)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(Chip(page, driver.Text("Book_Any"))).Not.ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    [Given(@"^""(\w+)"" may book only one resource of group ""([^""]+)""$")]
    public async Task OnlyOneOfGroup(string userName, string group)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await ResourceAsync(Laser, group, accessFor: [userName]);
        await ResourceAsync("Laser engraver", group, accessFor: []);
    }

    [Then(@"^no ""any"" is offered for ""([^""]+)""$")]
    public async Task NoAny(string group)
    {
        var chips = (await driver.PageAsync()).GetByTestId("resource-chips").Locator(".mud-chip");
        await Expect(chips).ToHaveTextAsync([Laser]);
    }

    [Given(@"^""([^""]+)"" is booked Monday (\d\d:\d\d)–(\d\d:\d\d) and ""([^""]+)"" is free$")]
    public async Task OneBookedOtherFree(string booked, string start, string end, string free)
    {
        await ResourceAsync(booked, Printing);
        await ResourceAsync(free, Printing);
        await BookedMonday(booked, start, end);
    }

    [When(@"^the user with ""any"" of ""([^""]+)"" selects Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task AnySelectsInterval(string group, string start, string end)
    {
        var page = await OpenBookAsync();
        await SelectAnyAsync(page, group);
        await DurationAsync(page, (int)(At(end) - At(start)).TotalHours);
        await DayAsync(page, At("00:00"));
        await StartButton(page, At(start)).ClickAsync();
    }

    [Then(@"^only ""([^""]+)"" is offered and preselected$")]
    public async Task OnlyOfferedAndPreselected(string resource)
    {
        var page = await driver.PageAsync();
        var chips = page.GetByTestId($"choice-{await driver.GroupAsync(Printing)}").Locator(".mud-chip");
        await Expect(chips).ToHaveCountAsync(1);
        await Expect(chips).ToHaveTextAsync(new Regex("^" + Regex.Escape(resource) + " · "));
        await Expect(chips).ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    [Given(@"^""([^""]+)"" and ""([^""]+)"" are free Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BothFree(string first, string second, string start, string end)
    {
        await ResourceAsync(first, Printing);
        await ResourceAsync(second, Printing);
    }

    /// <summary>Monday 12:00–13:00, the interval of the Given step.</summary>
    [When(@"^the user with ""any"" of ""([^""]+)"" chooses ""([^""]+)"" and saves$")]
    public async Task AnyChoosesAndSaves(string group, string resource)
    {
        await AnySelectsInterval(group, "12:00", "13:00");
        var page = await driver.PageAsync();
        await page.GetByTestId($"choice-{await driver.GroupAsync(group)}").Locator(".mud-chip")
            .Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(resource) + " · ") }).ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_Save"), Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/bookings/\d+$"));
    }

    [Then(@"^the booking contains ""([^""]+)""$")]
    public async Task BookingContains(string resource)
    {
        var page = await driver.GotoAsync(new Uri((await driver.PageAsync()).Url).AbsolutePath);
        var resources = page.Locator("table").Filter(new() { HasText = driver.Text("Book_PricePerHour") });
        await Expect(resources.GetByText(resource, new() { Exact = true })).ToBeVisibleAsync();
        foreach (var other in driver.ResourceNames.Where(n => n != resource))
        {
            await Expect(resources.GetByText(other, new() { Exact = true })).ToHaveCountAsync(0);
        }
    }

    [Given(@"^(\d\d:\d\d) is offered for ""any"" of ""([^""]+)"", then both printers are booked (\d\d:\d\d)–(\d\d:\d\d) by others$")]
    public async Task OfferedThenTaken(string time, string group, string start, string end)
    {
        await PrintersAsync();
        await SelectAnyHoursMonday(group, 1);
        var page = await driver.PageAsync();
        await Expect(StartButton(page, At(time))).ToBeVisibleAsync();
        await driver.CreateUserAsync("jdoe", [Permissions.BookResources], act: false);
        await driver.BookAsync("jdoe", Prusa, At(start), At(end));
        await driver.BookAsync("jdoe", "Prusa XL", At(start), At(end));
    }

    [When(@"^the user selects (\d\d:\d\d)$")]
    public async Task SelectStart(string time) => await StartButton(await driver.PageAsync(), At(time)).ClickAsync();

    [Then(@"^no resource choice is shown and (\d\d:\d\d) is no longer offered$")]
    public async Task NoChoice(string time)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Book_ResourceChoice"), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(StartButton(page, At(time))).ToHaveCountAsync(0);
        await Expect(StartButton(page, At("12:00"))).ToBeVisibleAsync();
    }

    [Given(@"^""([^""]+)"" is blocked from Monday (\d\d:\d\d) without end with reason ""([^""]+)""$")]
    public async Task BlockedOpenEnd(string resource, string start, string reason)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateBlockedTimeAsync([resource], At(start), null, reason);
    }

    [When(@"^""(\w+)"" selects ""([^""]+)""$")]
    public async Task UserSelectsResource(string userName, string resource)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/book");
        await Chip(page, resource).ClickAsync();
        await DurationAsync(page, 1);
    }

    /// <summary>The app writes "… is blocked from {day and time} until further notice: {reason}".</summary>
    [Then(@"^the page shows ""([^""]+) blocked from Monday (\d\d:\d\d) until further notice: ([^""]+)"" and no day from Monday on is selectable$")]
    public async Task BlockedOpenEndShown(string resource, string start, string reason)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("blocked-notes")).ToContainTextAsync(driver.Text("Book_BlockedOpen", resource, DayTime(At(start)), reason));
        for (var offset = 0; offset < 7; offset++)
        {
            await Expect(DayButton(page, At("00:00", offset))).ToBeDisabledAsync();
        }
    }

    [Given(@"^""([^""]+)"" with (\d+) instances has a blocked time with (\d+) instances? Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task PartlyBlocked(string resource, int instances, int blocked, string start, string end, string reason)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.Instances = instances);
        await driver.CreateBlockedTimeAsync([resource], At(start), At(end), reason, blocked);
    }

    [Then(@"^the note names ""([^""]+)""$")]
    public async Task NoteNames(string text) => await Expect((await driver.PageAsync()).GetByTestId("blocked-notes")).ToContainTextAsync(text);

    [Given(@"^""([^""]+)"" is free Monday (\d\d:\d\d)–(\d\d:\d\d) for ""(\w+)""$")]
    public async Task FreeFor(string resource, string start, string end, string userName)
    {
        await ResourceWithId3Async(resource);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
    }

    /// <summary>The link's date names a Monday; the step opens it for the app's Monday.</summary>
    [When(@"^""(\w+)"" opens `/book\?resource=(\d+)&start=\d{4}-\d\d-\d\dT(\d\d:\d\d)&end=\d{4}-\d\d-\d\dT(\d\d:\d\d)`$")]
    public async Task OpensLink(string userName, int resource, string start, string end)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        await driver.GotoAsync(Link(resource, start, end));
    }

    [Then(@"^the details step for ""([^""]+)"", Monday (\d\d:\d\d)–(\d\d:\d\d) is shown$")]
    public async Task DetailsStepShown(string resource, string start, string end)
    {
        var page = await driver.PageAsync();
        await Expect(Chip(page, resource)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByText(driver.Period(At(start), At(end)), new() { Exact = true })).ToBeVisibleAsync();
    }

    [Given(@"^""([^""]+)"" was booked Monday (\d\d:\d\d)–(\d\d:\d\d) after the link was created$")]
    public async Task BookedAfterLink(string resource, string start, string end)
    {
        await ResourceWithId3Async(resource);
        await driver.CreateUserAsync("bsmith", [Permissions.BookResources], act: false);
        await driver.BookAsync("bsmith", resource, At(start), At(end));
    }

    [When(@"^""(\w+)"" opens the link for (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task OpensLinkFor(string userName, string start, string end) => OpensLink(userName, 3, start, end);

    [Then(@"^the start times of Monday for (\d+) hours are shown without (\d\d:\d\d)$")]
    public async Task StartTimesForHours(int hours, string taken)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("duration-chips").Locator(".mud-chip-selected")).ToHaveTextAsync(driver.Text("Book_Hours", hours));
        await Expect(page.GetByText(At("00:00").ToString("D", driver.Culture), new() { Exact = true })).ToBeVisibleAsync();
        // 12:00–14:00 overlaps the booking too; 14:00 is the first free start.
        var first = StartButton(page, At("14:00"));
        await Expect(first).ToHaveTextAsync(new Regex(Regex.Escape(Time(At("14:00")) + "–" + Time(At("14:00").AddHours(hours))) + "$"));
        await Expect(StartButton(page, At(taken))).ToHaveCountAsync(0);
        await Expect(page.Locator(".mud-alert-text-error")).ToHaveCountAsync(0);
    }

    /// <summary>The event is Monday 13:00–15:00.</summary>
    [Given(@"^""(\w+)"" is responsible for the event ""([^""]+)"" that uses ""([^""]+)""$")]
    public async Task ResponsibleForEvent(string userName, string name, string resource)
    {
        await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await driver.CreateEventAsync(new EventInput(name, null, At("13:00"), At("15:00"), null, null, driver.User(userName).Id,
            [new EventResourceInput(driver.Resource(resource), EventResourceMode.Use, null)]));
    }

    [Then(@"^the booking of ""([^""]+)"" shows ""([^""]+)"" without ""Cancel""$")]
    public async Task EventBookingShown(string resource, string label)
    {
        var page = await driver.PageAsync();
        var row = MyRows(page).Filter(new() { HasText = resource });
        await Expect(row).ToHaveCountAsync(1);
        await Expect(row.Locator(".mud-chip")).ToHaveTextAsync(label);
        await Expect(row.GetByRole(AriaRole.Button)).ToHaveCountAsync(0);
        await row.GetByRole(AriaRole.Link).ClickAsync();
        await Expect(page.GetByTestId("event-booking")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Booking_Cancel") })).ToHaveCountAsync(0);
        await Expect(page.GetByText(driver.Text("Booking_Edit"), new() { Exact = true })).ToHaveCountAsync(0);
    }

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
        if (!new Uri(page.Url).AbsolutePath.StartsWith("/book"))
        {
            page = await driver.GotoAsync("/book");
        }

        _hintBeforeChoice = await page.GetByTestId("book-for-continue").IsVisibleAsync();
        _resourcesBeforeChoice = await page.GetByTestId("booking-resources").IsVisibleAsync();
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
        Assert.False(result.Succeeded);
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
    [Given(@"^""(\w+)"" holds ""([^""]+)"" and opens `/book\?resource=(\d+)&start=\d{4}-\d\d-\d\dT(\d\d:\d\d)&end=\d{4}-\d\d-\d\dT(\d\d:\d\d)` from the calendar$")]
    public async Task OpensFromCalendar(string staff, string permission, int resource, string start, string end)
    {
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

    private DateTime _start;
    private DateTime _end;

    [Then(@"^before the choice only ""Book for"", ""For me"" and a hint to choose the user are shown, and after it resource (\d+) and the time are preselected if ""(\w+)"" may book them$")]
    public async Task PreselectedAfterChoice(int resource, string userName)
    {
        Assert.True(_hintBeforeChoice);
        Assert.False(_resourcesBeforeChoice);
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

    private DateTime At(string time, int offset = 0) => driver.Day(offset, 0) + TimeSpan.Parse(time);

    private string Time(DateTime at) => at.ToString("t", driver.Culture);

    private string DayTime(DateTime at)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = driver.Culture;
        try
        {
            return BookingFormat.DayTime(at);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    private string Link(int resource, string start, string end) =>
        $"/book?resource={resource}&start={At(start):yyyy-MM-ddTHH:mm}&end={At(end):yyyy-MM-ddTHH:mm}";

    /// <summary>"The user" is a member who holds "Book resources" only, so the page shows no "Book for" step.</summary>
    private async Task<IPage> OpenBookAsync()
    {
        if (driver.Actor is null)
        {
            await driver.EnsureUserAsync(Member, Permissions.BookResources);
        }

        await driver.ActAsync();
        return await driver.GotoAsync("/book");
    }

    private async Task<IPage> CurrentOrOpenBookAsync()
    {
        var page = await driver.PageAsync();
        return new Uri(page.Url).AbsolutePath == "/book" ? page : await OpenBookAsync();
    }

    private static ILocator Chip(IPage page, string name) =>
        page.GetByTestId("resource-chips").Locator(".mud-chip").Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(name) + "$") });

    /// <summary>Clicks a resource chip and waits until the page shows it selected, so the next click is not lost while it renders.</summary>
    private static async Task SelectChipAsync(IPage page, string name)
    {
        await Chip(page, name).ClickAsync();
        await Expect(Chip(page, name)).ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    private static async Task ClickGroupAsync(IPage page, string group) =>
        await page.GetByTestId("group-chips").Locator(".mud-chip").Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(group) + "$") }).ClickAsync();

    /// <summary>Filters by <paramref name="group"/> and selects its "any" chip.</summary>
    private async Task SelectAnyAsync(IPage page, string group)
    {
        var groupChip = page.GetByTestId("group-chips").Locator(".mud-chip").Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(group) + "$") });
        if (!(await groupChip.GetAttributeAsync("class") ?? "").Contains("mud-chip-selected"))
        {
            await groupChip.ClickAsync();
        }

        await Chip(page, driver.Text("Book_Any")).ClickAsync();
    }

    private async Task DurationAsync(IPage page, int hours) =>
        await page.GetByTestId("duration-chips").GetByText(driver.Text("Book_Hours", hours), new() { Exact = true }).ClickAsync();

    private async Task DurationFieldAsync(IPage page, string hours)
    {
        var field = page.GetByLabel(driver.Text("Book_DurationHours"));
        // Typed key by key like a user; the numeric field handles keys itself and commits on leaving the field.
        await field.ClickAsync();
        await field.PressAsync("Control+A");
        await field.PressSequentiallyAsync(hours);
        await field.PressAsync("Tab");
    }

    private static ILocator DayButton(IPage page, DateTime day) =>
        page.GetByTestId("day-picker").GetByRole(AriaRole.Button, new() { Name = day.Day.ToString(), Exact = true });

    private static async Task DayAsync(IPage page, DateTime day) => await DayButton(page, day).ClickAsync();

    private static ILocator StartButtons(IPage page) => page.GetByTestId("start-times").GetByRole(AriaRole.Button);

    private ILocator StartButton(IPage page, DateTime at) =>
        StartButtons(page).Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(Time(at)) + "–") });

    /// <summary>Selects <paramref name="resources"/>, the duration, Monday and <paramref name="start"/>.</summary>
    private async Task ChooseAsync(IPage page, IReadOnlyList<string> resources, int hours, DateTime start)
    {
        foreach (var resource in resources)
        {
            await SelectChipAsync(page, resource);
        }

        await DurationAsync(page, hours);
        await DayAsync(page, start.Date);
        await StartButton(page, start).ClickAsync();
    }

    private async Task ChooseUserAsync(IPage page, string userName)
    {
        await page.GetByTestId("book-for").FillAsync(userName);
        await page.GetByRole(AriaRole.Option).Filter(new() { HasText = userName }).ClickAsync();
    }

    /// <summary>
    /// Opens the select labelled <paramref name="label"/>. A form that is still loading can render again and close the list, so the click
    /// is repeated until options show.
    /// </summary>
    private static async Task OpenSelectAsync(IPage page, string label)
    {
        var select = page.Locator(".mud-select").Filter(new() { HasText = label }).First;
        for (var attempt = 1; ; attempt++)
        {
            await select.ClickAsync();
            try
            {
                await page.GetByRole(AriaRole.Option).First.WaitForAsync(new() { Timeout = 2000 });
                return;
            }
            catch (TimeoutException) when (attempt < 3)
            {
            }
        }
    }

    private async Task SelectTimeAsync(IPage page, string label, string time)
    {
        await OpenSelectAsync(page, driver.Text(label));
        await page.GetByRole(AriaRole.Option, new() { Name = time, Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Option)).ToHaveCountAsync(0);
    }

    /// <summary>Rows of the own bookings: the first table, before the event registrations and the view "All bookings".</summary>
    private static ILocator MyRows(IPage page) => page.Locator(".mud-table").First.Locator("tbody tr");

    private ILocator AllRows(IPage page) =>
        page.Locator(".mud-table").Filter(new() { Has = page.GetByText(driver.Text("Booking_BookedBy"), new() { Exact = true }) }).Locator("tbody tr");

    private async Task ResourceAsync(string name, string group, Action<Resource>? configure = null, IReadOnlyCollection<string>? accessFor = null)
    {
        var groupId = await driver.GroupAsync(group);
        await driver.CreateResourceAsync(name, accessFor, configure: r =>
        {
            r.GroupId = groupId;
            configure?.Invoke(r);
        });
    }

    private async Task PrintersAsync()
    {
        await ResourceAsync(Prusa, Printing);
        await ResourceAsync("Prusa XL", Printing);
    }

    /// <summary>Creates two other resources first, so that <paramref name="name"/> gets id 3 as the links in the spec expect.</summary>
    private async Task ResourceWithId3Async(string name, Action<Resource>? configure = null)
    {
        await driver.CreateResourceAsync(Prusa);
        await driver.CreateResourceAsync("Ultimaker");
        Assert.Equal(3, await driver.CreateResourceAsync(name, configure: configure));
    }

    /// <summary>
    /// <c>/book</c> needs "Book resources" (see "Navigation entry and page access"); staff in scenarios that name only "Book for others"
    /// get it through a role, the other permissions stay as the scenario says.
    /// </summary>
    private async Task EnsureCanBookAsync(string staff)
    {
        if (!driver.HasRole("Booking"))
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
