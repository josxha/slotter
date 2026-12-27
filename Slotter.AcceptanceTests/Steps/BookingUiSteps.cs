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
/// Booking page and edit form; "Book for" and the bookings list are in the other parts of this class. "Monday" is the app's today;
/// resources open Monday–Friday 12:00–18:00 unless a step says otherwise. Links in the spec name a fixed Monday; steps open them for the app's Monday instead.
/// </summary>
[Binding]
[Scope(Feature = "booking-ui")]
public sealed partial class BookingUiSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";
    private const string Prusa = "Prusa MK4";
    private const string Printing = "3D printing";
    private const string LaserCutting = "Laser cutting";
    private const string Member = "member1";
    private string? _resource;
    private int? _bookingId;
    private string? _group;
    private DateTime _start;
    private DateTime _end;

    /// <summary>A link to resource 3 implies that it exists; the Given steps of these scenarios do not create it.</summary>
    [BeforeScenario]
    public void ArrangeOnOpen() =>
        driver.BeforeOpen = async path =>
        {
            if (Regex.IsMatch(path, @"^/book\?resource=3(&|$)") && driver.ResourceNames.Count == 0)
            {
                await ResourceWithId3Async(Laser);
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

    /// <summary>"Standard" and "Premium" are usable by all; "Expert" only by role "Staff", which the user does not hold.</summary>
    [Given(@"^""([^""]+)"" with required option ""([^""]+)""$")]
    public async Task RequiredOption(string resource, string option)
    {
        var staffRole = await driver.RoleAsync("Staff");
        var optionId = await driver.OptionAsync(option,
            new ResourceOptionValue { Name = "Standard", PriceMode = PriceMode.Adds },
            new ResourceOptionValue { Name = "Premium", Price = 2m, PriceMode = PriceMode.Adds },
            new ResourceOptionValue { Name = "Expert", PriceMode = PriceMode.Adds, UsableByAll = false, Roles = [new ResourceOptionValueRole { RoleId = staffRole }] });
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = optionId, Required = true }]);
    }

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
        await Expect(page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("^Expert") })).ToHaveCountAsync(0);
    }

    /// <summary>The user also has a booking of the resource Tuesday 13:00–14:00 for the edit form.</summary>
    [Given(@"^""([^""]+)"" with slot length (\d+) is selected$")]
    public async Task SlotLength(string resource, int slot)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.SlotMinutes = slot);
        var page = await OpenBookAsync();
        _bookingId = await driver.BookAsync(driver.Actor!, resource, At("13:00", 1), At("14:00", 1));
        await SelectChipAsync(page, resource);
    }

    [Given(@"^""any"" of ""([^""]+)"" is selected, with ""([^""]+)"" \(slot length (\d+)\) and ""([^""]+)"" \(slot length (\d+)\)$")]
    public async Task AnyWithSlotLengths(string group, string first, int firstSlot, string second, int secondSlot)
    {
        await ResourceAsync(first, group, r => r.SlotMinutes = firstSlot);
        await ResourceAsync(second, group, r => r.SlotMinutes = secondSlot);
        var page = await OpenBookAsync();
        await SelectAnyAsync(page, group);
        await Expect(Chip(page, driver.Text("Book_Any"))).ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    [When(@"^the user opens the start times \(booking page\) or the start selection \(edit form\)$")]
    public async Task OpenStartTimes()
    {
        var page = await driver.PageAsync();
        await DurationAsync(page, 1);
        await DayAsync(page, At("00:00"));
    }

    /// <summary>Checks the booking page, then the start selection of the edit form.</summary>
    [Then(@"^only times every (\d+) minutes are offered$")]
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
        await Expect(page.Locator(".mud-alert-text-error")).ToHaveCountAsync(0);
        await Expect(page).ToHaveURLAsync(new Regex("/book$"));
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
        var expected = Regex.Matches(list, @"\d\d:\d\d").Select(m => "^" + Regex.Escape(Time(At(m.Value))) + " ?–").ToList();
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
        _start = At(start);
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
        _end = At(end);
    }

    /// <summary>The new price is the new interval at the resource's 5.00 per hour.</summary>
    [Then(@"^the form shows the check result and the new price$")]
    public async Task CheckAndPrice()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Book_CheckOk"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.Locator("tr").Filter(new() { HasText = driver.Text("Booking_Field_Total") }).Last)
            .ToContainTextAsync(CurrencyFormat.Format(5m * (decimal)(_end - _start).TotalHours, "EUR"));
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

    /// <summary>"Prusa MK4" and "Prusa XL" in group "3D printing", "Laser cutter" in group "Laser cutting".</summary>
    [Given(@"^""([^""]+)"" is selected$")]
    public async Task ResourceIsSelected(string resource)
    {
        await PrintersAsync();
        await ResourceAsync(Laser, LaserCutting);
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
    public async Task SelectResource(string resource)
    {
        _resource = resource;
        var page = await CurrentOrOpenBookAsync();
        if (resource == Laser)
        {
            // The group filter of the Given shows only the printers; add the laser's group.
            await ClickGroupAsync(page, LaserCutting);
            await Expect(Chip(page, resource)).ToBeVisibleAsync();
        }

        await Chip(page, resource).ClickAsync();
    }

    [Then(@"^only ""([^""]+)"" is selected$")]
    public async Task OnlySelected(string resource)
    {
        var page = await driver.PageAsync();
        await Expect(Chip(page, resource)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(page.GetByTestId("resource-chips").Locator(".mud-chip-selected")).ToHaveCountAsync(1);
    }

    /// <summary>The page lists the resources of <paramref name="group"/>, filtered by its group chip, with one "any" chip.</summary>
    [Then(@"^""any"" of ""([^""]+)"" is no longer selected$")]
    public async Task AnyNoLongerSelected(string group)
    {
        var page = await driver.PageAsync();
        await Expect(GroupChip(page, group)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(Chip(page, _resource!)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(Chip(page, driver.Text("Book_Any"))).Not.ToHaveClassAsync(new Regex("mud-chip-selected"));
    }

    [Given(@"^""(\w+)"" may book only one resource of group ""([^""]+)""$")]
    public async Task OnlyOneOfGroup(string userName, string group)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        await ResourceAsync(Laser, group, accessFor: [userName]);
        await ResourceAsync("Laser engraver", group, accessFor: []);
        _resource = Laser;
    }

    /// <summary>The group filter shows the one resource the user may book and no "any" chip.</summary>
    [Then(@"^no ""any"" is offered for ""([^""]+)""$")]
    public async Task NoAny(string group)
    {
        var page = await driver.PageAsync();
        await Expect(GroupChip(page, group)).ToHaveClassAsync(new Regex("mud-chip-selected"));
        await Expect(page.GetByTestId("resource-chips").Locator(".mud-chip")).ToHaveTextAsync([_resource!]);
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
        _group = group;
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
        (_start, _end) = (At(start), At(end));
    }

    /// <summary>The interval of the Given step.</summary>
    [When(@"^the user with ""any"" of ""([^""]+)"" chooses ""([^""]+)"" and saves$")]
    public async Task AnyChoosesAndSaves(string group, string resource)
    {
        await AnySelectsInterval(group, _start.ToString("HH:mm"), _end.ToString("HH:mm"));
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
        var resources = page.Locator("table").Filter(new() { HasText = driver.Text("Book_Rate") });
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
        // The start times re-render first, so the check of the choice runs after the app reacted to the click.
        await Expect(StartButton(page, At(time))).ToHaveCountAsync(0);
        await Expect(StartButton(page, At("12:00"))).ToBeVisibleAsync();
        await Expect(page.Locator("[data-testid^='choice-']")).ToHaveCountAsync(0);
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
        // This month and the next: no day is selectable and the page says that the month has no free start time.
        for (var month = 0; month < 2; month++)
        {
            if (month > 0)
            {
                await page.GetByTestId("day-picker").Locator(".mud-picker-nav-button-next").ClickAsync();
            }

            await Expect(page.GetByText(driver.Text("Book_NoFreeDay"), new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByTestId("day-picker").Locator("button.mud-day")).Not.ToHaveCountAsync(0);
            await Expect(page.GetByTestId("day-picker").Locator("button.mud-day:not([disabled])")).ToHaveCountAsync(0);
        }
    }

    [Given(@"^""([^""]+)"" with (\d+) instances has a block with (\d+) instances? Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task PartlyBlocked(string resource, int instances, int blocked, string start, string end, string reason)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.Instances = instances);
        await driver.CreateBlockedTimeAsync([resource], At(start), At(end), reason, blocked);
    }

    [Given(@"^""([^""]+)"" with the instances ""([^""]+)"" and ""([^""]+)"" has a block of instance ""([^""]+)"" Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task InstanceBlocked(string resource, string first, string second, string instance, string start, string end, string reason)
    {
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.Instances = 2;
            r.NamedInstances = [new() { Name = first }, new() { Name = second }];
        });
        await driver.CreateBlockedTimeAsync([resource], At(start), At(end), reason, instanceNames: [instance]);
    }

    /// <summary>The app writes "{resource} {instances} is blocked {interval}: {reason}".</summary>
    [Then(@"^the page shows ""([^""]+) blocked Monday (\d\d:\d\d)–(\d\d:\d\d): ([^""]+)"" and Monday is selectable$")]
    public async Task InstanceBlockShown(string subject, string start, string end, string reason)
    {
        var page = await driver.PageAsync();
        var interval = driver.InUiCulture(() => BookingFormat.Interval(At(start), At(end)));
        await Expect(page.GetByTestId("blocked-notes")).ToContainTextAsync(driver.Text("Book_Blocked", subject, interval, reason));
        await Expect(DayButton(page, At("00:00"))).ToBeEnabledAsync();
    }

    /// <summary>The day picker shows the free days first; the notes load with them.</summary>
    [Then(@"^no note about a block is shown and Monday is selectable$")]
    public async Task NoNote()
    {
        var page = await driver.PageAsync();
        await Expect(DayButton(page, At("00:00"))).ToBeEnabledAsync();
        await Expect(page.GetByTestId("blocked-note")).ToHaveCountAsync(0);
    }

    [Given(@"^""([^""]+)"" is blocked Monday (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)"" and ""([^""]+)"" is free$")]
    public async Task OneBlockedOtherFree(string blocked, string start, string end, string reason, string free)
    {
        await ResourceAsync(blocked, Printing);
        await ResourceAsync(free, Printing);
        await driver.CreateBlockedTimeAsync([blocked], At(start), At(end), reason);
    }

    [Given(@"^""([^""]+)"" is free Monday (\d\d:\d\d)–(\d\d:\d\d) for ""(\w+)""$")]
    public async Task FreeFor(string resource, string start, string end, string userName)
    {
        await ResourceWithId3Async(resource);
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
    }

    [Given(@"^""([^""]+)"" with price (\d+\.\d\d) per (hour|day) is free Monday (\d\d:\d\d)–(\d\d:\d\d) for ""(\w+)""$")]
    public async Task WithPriceFreeFor(string resource, decimal price, string unit, string start, string end, string userName)
    {
        await ResourceWithId3Async(resource, r => (r.Price, r.PriceUnit) = (price, Patterns.PriceUnit(unit)));
        await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
    }

    [Then(@"^the details step shows the price ""([^""]+)""$")]
    public async Task DetailsPrice(string text) =>
        await Expect(PriceTable(await driver.PageAsync()).GetByRole(AriaRole.Cell, new() { Name = text, Exact = true })).ToBeVisibleAsync();

    [Then(@"^the details step shows the total ""([^""]+)""$")]
    public async Task DetailsTotal(string text) =>
        await Expect(PriceTable(await driver.PageAsync()).GetByRole(AriaRole.Row).Filter(new() { HasText = driver.Text("Booking_Field_Total") })
            .GetByRole(AriaRole.Cell).Last).ToHaveTextAsync(text);

    private ILocator PriceTable(IPage page) => page.Locator("table").Filter(new() { HasText = driver.Text("Book_Rate") });

    /// <summary>The link's dates name a Monday; the step opens it for the app's Monday.</summary>
    [When(@"^""(\w+)"" opens `/book\?resource=(\d+)&start=(\d{4}-\d\d-\d\d)T(\d\d:\d\d)&end=(\d{4}-\d\d-\d\d)T(\d\d:\d\d)`$")]
    public Task OpensLink(string userName, int resource, string startDate, string start, string endDate, string end)
    {
        // The end may lie on a later day than the Monday of the start.
        var days = DateOnly.ParseExact(endDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
            .DayNumber - DateOnly.ParseExact(startDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture).DayNumber;
        return OpenLinkAsync(userName, resource, OnMonday(startDate, start), end, days);
    }

    [When(@"^""(\w+)"" opens the booking page of ""([^""]+)"" for Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public Task OpensBookingPage(string userName, string resource, string start, string end) =>
        OpenLinkAsync(userName, driver.Resource(resource), start, end);

    private async Task OpenLinkAsync(string userName, int resource, string start, string end, int endDays = 0)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        await driver.GotoAsync(Link(resource, start, end, endDays));
    }

    [Given(@"^""([^""]+)"" with minimum duration (\d+) and ""(\w+)"" holds ""Ignore minimum duration""$")]
    public async Task MinimumDurationAndOverride(string resource, int minutes, string userName)
    {
        await driver.CreateResourceAsync(resource, configure: r => r.MinDurationMinutes = minutes);
        _resource = resource;
        await driver.EnsureUserAsync(userName, Permissions.BookResources, Permissions.IgnoreMinimumDuration);
    }

    [When(@"^""(\w+)"" selects ""([^""]+)"" and (\d+) hours? on `/book`$")]
    public async Task UserSelectsOnBook(string userName, string resource, int hours)
    {
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/book");
        await SelectChipAsync(page, resource);
        await DurationAsync(page, hours);
        await DayAsync(page, At("00:00"));
    }

    [Then(@"^start times are offered$")]
    public async Task StartTimesOffered()
    {
        var page = await driver.PageAsync();
        await Expect(StartButton(page, At("12:00"))).ToBeVisibleAsync();
        // 1 hour: the last start is 17:00, which a 2-hour minimum would not allow.
        await Expect(StartButton(page, At("17:00"))).ToBeVisibleAsync();
    }

    [Then(@"^the details step shows the warning ""([^""]+)""$")]
    public async Task DetailsWarning(string text)
    {
        var page = await driver.PageAsync();
        await StartButton(page, At("12:00")).ClickAsync();
        var warning = page.GetByTestId("booking-warning");
        await Expect(warning).ToContainTextAsync(text);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_Save") })).ToBeEnabledAsync();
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
    public Task OpensLinkFor(string userName, string start, string end) => OpenLinkAsync(userName, 3, start, end);

    [Then(@"^the start times of Monday for (\d+) hours are shown without (\d\d:\d\d)$")]
    public async Task StartTimesForHours(int hours, string taken)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Book_Details"), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("duration-chips").Locator(".mud-chip-selected")).ToHaveTextAsync(driver.Text("Book_Hours", hours));
        await Expect(page.GetByText(At("00:00").ToString("D", driver.Culture), new() { Exact = true })).ToBeVisibleAsync();
        // 12:00–14:00 overlaps the booking too; 14:00 is the first free start.
        var first = StartButtons(page).First;
        await Expect(first).ToHaveTextAsync(new Regex(Regex.Escape(Time(At("14:00")) + "–" + Time(At("14:00").AddHours(hours))) + "$"));
        await Expect(StartButton(page, At(taken))).ToHaveCountAsync(0);
        await Expect(page.Locator(".mud-alert-text-error")).ToHaveCountAsync(0);
    }

    [Given(@"^""([^""]+)"" \(slot (\d+)\) is open around the clock$")]
    public async Task OpenAroundTheClock(string resource, int slot)
    {
        await AroundTheClockAsync(resource, r => r.SlotMinutes = slot);
        _resource = resource;
    }

    [When(@"^the user selects ""([^""]+)"", (\d+) hours and (\w+ \d+ \w+ \d{4})$")]
    public async Task SelectResourceHoursAndDay(string resource, int hours, string day)
    {
        var page = await OpenBookAsync();
        await SelectChipAsync(page, resource);
        await DurationFieldAsync(page, hours.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await DayAsync(page, SpecDay(day));
    }

    /// <summary>The button of a start time whose end is on a later day reads "{start} – {end}".</summary>
    [Then(@"^the start time (\d\d:\d\d) reads ""([^""]+)""$")]
    public async Task StartTimeReads(string time, string text)
    {
        var buttons = StartButtons(await driver.PageAsync()).Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(Time(At(time))) + @"\s") });
        await Expect(buttons).ToHaveCountAsync(1);
        await Expect(buttons).ToHaveTextAsync(text);
    }

    [Given(@"^""([^""]+)"" is blocked (Monday|Tuesday|Wednesday|Thursday|Friday) (\d\d:\d\d)–(\d\d:\d\d) with reason ""([^""]+)""$")]
    public async Task BlockedOnDay(string resource, string day, string start, string end, string reason)
    {
        var offset = Enum.Parse<DayOfWeek>(day) - DayOfWeek.Monday;
        await driver.CreateResourceAsync(resource);
        await driver.CreateBlockedTimeAsync([resource], At(start, offset), At(end, offset), reason);
    }

    [When(@"^""(\w+)"" selects ""([^""]+)"", (\d+) hours?, Monday and (\d\d:\d\d)$")]
    public async Task UserSelectsStart(string userName, string resource, int hours, string start)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/book");
        await ChooseAsync(page, [resource], hours, At(start));
        await Expect(StartButton(page, At(start))).ToHaveClassAsync(new Regex("mud-button-filled"));
    }

    /// <summary>MudBlazor marks the severity of an alert with the class <c>mud-alert-text-{severity}</c>.</summary>
    [Then(@"^the note about the block is shown as (information|a warning)$")]
    public async Task NoteSeverity(string severity)
    {
        var note = (await driver.PageAsync()).GetByTestId("blocked-note");
        await Expect(note).ToHaveCountAsync(1);
        await Expect(note).ToHaveClassAsync(new Regex(severity == "information" ? "mud-alert-text-info" : "mud-alert-text-warning"));
    }

    /// <summary>Creates <paramref name="resource"/> open every day 00:00–00:00; a booking may end on a later day.</summary>
    private async Task AroundTheClockAsync(string resource, Action<Resource>? configure = null)
    {
        var schedule = new OpeningHoursSchedule { Name = "Around the clock" };
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 0, EndMinute = 24 * 60 });
        }

        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            r.DefaultScheduleId = scheduleId;
            r.EndRule = EndRule.EndMayExceed;
            configure?.Invoke(r);
        });
    }

    /// <summary>A date as the spec writes it, e.g. "Monday 14 January 2030"; it must be the app's Monday or a day after it.</summary>
    private DateTime SpecDay(string text)
    {
        var day = DateTime.ParseExact(text, "dddd d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(day >= driver.Day(0, 0), $"{text} lies before the app's today.");
        return day;
    }

    private DateTime At(string time, int offset = 0) => driver.Day(offset, 0) + TimeSpan.Parse(time);

    private string Time(DateTime at) => at.ToString("t", driver.Culture);

    private string DayTime(DateTime at) => driver.InUiCulture(() => BookingFormat.DayTime(at));

    /// <summary>Links in the spec name a fixed Monday; the steps map it to the app's Monday and fail for any other day.</summary>
    private static string OnMonday(string date, string time)
    {
        var day = DateOnly.ParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(day.DayOfWeek == DayOfWeek.Monday, $"The link's date {date} is not a Monday; the step maps only Mondays.");
        return time;
    }

    private string Link(int resource, string start, string end, int endDays = 0) =>
        $"/book?resource={resource}&start={At(start):yyyy-MM-ddTHH:mm}&end={At(end, endDays):yyyy-MM-ddTHH:mm}";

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

    private static ILocator GroupChip(IPage page, string group) =>
        page.GetByTestId("group-chips").Locator(".mud-chip").Filter(new() { HasTextRegex = new Regex("^" + Regex.Escape(group) + "$") });

    private static async Task ClickGroupAsync(IPage page, string group) => await GroupChip(page, group).ClickAsync();

    /// <summary>Filters by <paramref name="group"/> and selects its "any" chip.</summary>
    private async Task SelectAnyAsync(IPage page, string group)
    {
        var groupChip = GroupChip(page, group);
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

    /// <summary>The day button of the shown month, found by its accessible name: MudBlazor names day buttons by the full date ("D") in the UI culture.</summary>
    private ILocator DayButton(IPage page, DateTime day) =>
        page.GetByTestId("day-picker").GetByRole(AriaRole.Button, new() { Name = day.ToString("D", driver.UiCulture), Exact = true });

    private async Task DayAsync(IPage page, DateTime day) => await DayButton(page, day).ClickAsync();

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

    /// <summary>
    /// Opens the select labelled <paramref name="label"/>. A form that is still loading can render again and close the list; the select
    /// is clicked again only when no list is open, so a slow list is not closed by a second click.
    /// </summary>
    private static async Task OpenSelectAsync(IPage page, string label)
    {
        var select = page.Locator(".mud-select").Filter(new() { HasText = label }).First;
        var options = page.GetByRole(AriaRole.Option);
        await select.ClickAsync();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await options.First.WaitForAsync(new() { Timeout = 2000 });
                return;
            }
            catch (TimeoutException) when (attempt < 5)
            {
                if (await page.Locator(".mud-popover-open").CountAsync() == 0)
                {
                    await select.ClickAsync();
                }
            }
        }
    }

    private async Task SelectTimeAsync(IPage page, string label, string time)
    {
        await OpenSelectAsync(page, driver.Text(label));
        await page.GetByRole(AriaRole.Option, new() { Name = time, Exact = true }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Option)).ToHaveCountAsync(0);
    }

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
}
