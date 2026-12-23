using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Events;
using Slotter.Home;
using Slotter.OpeningHours;
using Slotter.Tests.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Home page: actions, agenda and upcoming events. "Today" is the app's Monday; "next week" is the following Monday. Resources open
/// Monday–Friday 08:00–20:00, so bookings in the morning are possible.
/// </summary>
[Binding]
[Scope(Feature = "home-page")]
public sealed class HomeSteps(SlotterDriver driver)
{
    private const string Laser = "Laser cutter";
    private DateTime _bookingStart;
    private int _event;

    [When(@"^a visitor who is not signed in selects ""Register for an event""$")]
    public async Task VisitorSelectsRegister()
    {
        var page = await driver.GotoAsync("/");
        await page.GetByTestId("home-register").ClickAsync();
    }

    [Then(@"^the sign-in page opens and after signing in `([^`]+)` is shown$")]
    public async Task SignInThenShown(string path)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/account/login"));
        await driver.EnsureUserAsync("visitor");
        await driver.SubmitLoginAsync("visitor");
        await Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(path) + "$"));
    }

    [Given(@"^""(\w+)"" does not hold ""Book resources""$")]
    public async Task WithoutBookResources(string userName) => await driver.CreateUserAsync(userName, []);

    /// <summary>Another action is shown ("Booking calendar" when signed in, "Register for an event" for visitors), so the page has rendered its actions.</summary>
    [Then(@"^""Book a resource"" is not shown$")]
    public async Task BookNotShown()
    {
        var actions = (await driver.PageAsync()).GetByTestId("home-actions");
        await Expect(actions.GetByRole(AriaRole.Link).First).ToBeVisibleAsync();
        await Expect(actions.GetByText(driver.Text("Home_Book"), new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Given(@"^""(\w+)"" has a booking of ""([^""]+)"" tomorrow (\d\d:\d\d)–(\d\d:\d\d), is registered for ""([^""]+)"" in (\d+) days and may register for ""([^""]+)"" in (\d+) days$")]
    public async Task OwnItems(string userName, string resource, string start, string end, string registered, int registeredIn, string open, int openIn)
    {
        await UserAsync(userName);
        await ResourceAsync(resource);
        _bookingStart = At(start, 1);
        await driver.BookAsync(userName, resource, _bookingStart, At(end, 1));
        await driver.RegisterAsync(userName, await EventAsync(registered, At("14:00", registeredIn)));
        await EventAsync(open, At("14:00", openIn));
    }

    [Then(@"^the agenda lists the booking under tomorrow, ""([^""]+)"" highlighted as registered and ""([^""]+)"" as open for registration$")]
    public async Task AgendaListsOwnItems(string registered, string open)
    {
        var page = await driver.PageAsync();
        var booking = DayItems(page, _bookingStart).Filter(new() { HasText = Laser });
        await Expect(booking).ToHaveAttributeAsync("data-kind", nameof(AgendaKind.Booking));
        var registeredItem = Item(page, registered);
        await Expect(registeredItem).ToHaveAttributeAsync("data-kind", nameof(AgendaKind.Registered));
        await Expect(registeredItem.Locator("[data-highlighted='true']")).ToHaveTextAsync(driver.Text("Home_Kind_Registered"));
        var openItem = Item(page, open);
        await Expect(openItem).ToHaveAttributeAsync("data-kind", nameof(AgendaKind.Open));
        await Expect(openItem.Locator("[data-highlighted='false']")).ToHaveTextAsync(driver.Text("Home_Kind_Open"));
    }

    [Given(@"^""(\w+)"" has a booking in (\d+) days$")]
    public async Task BookingInDays(string userName, int days)
    {
        await UserAsync(userName);
        await ResourceAsync(Laser);
        await driver.BookAsync(userName, Laser, At("13:00", days), At("14:00", days));
    }

    /// <summary>The agenda has rendered (heading shown) and lists no booking.</summary>
    [Then(@"^the booking is not listed$")]
    public async Task BookingNotListed()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("home-agenda").GetByRole(AriaRole.Heading, new() { Name = driver.Text("Home_Agenda") })).ToBeVisibleAsync();
        await Expect(Items(page).And(page.Locator($"[data-kind='{AgendaKind.Booking}']"))).ToHaveCountAsync(0);
    }

    [Then(@"^""(\w+)"" sees it in the agenda$")]
    public async Task SeesInAgenda(string userName)
    {
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/");
        var item = DayItems(page, _bookingStart);
        await Expect(item).ToHaveCountAsync(1);
        await Expect(item).ToHaveAttributeAsync("data-kind", nameof(AgendaKind.Booking));
        await Expect(item).ToContainTextAsync(Laser);
    }

    [Given(@"^""(\w+)"" cancelled the registration for ""([^""]+)""$")]
    public async Task CancelledRegistration(string userName, string name)
    {
        await UserAsync(userName);
        var id = await EventAsync(name, At("14:00", 3));
        await driver.RegisterAsync(userName, id);
        using var scope = driver.Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<EventRegistrationService>()
            .CancelOwnAsync(AccessControlFixture.Principal(driver.User(userName)), id);
        Assert.True(result.Succeeded);
    }

    /// <summary>The agenda has rendered (heading shown) and has no item with that name.</summary>
    [Then(@"^""([^""]+)"" is not listed$")]
    public async Task NotListed(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("home-agenda").GetByRole(AriaRole.Heading, new() { Name = driver.Text("Home_Agenda") })).ToBeVisibleAsync();
        await Expect(Item(page, name)).ToHaveCountAsync(0);
    }

    /// <summary>"Running workshop" runs today 08:00–12:00 (the clock is at 09:00); "Full workshop" has 1 place, taken by "anna".</summary>
    [Given(@"^""([^""]+)"" has started and ""([^""]+)"" next week has no free places, ""(\w+)"" is registered for neither$")]
    public async Task RunningAndFull(string running, string full, string userName)
    {
        await UserAsync(userName);
        await UserAsync("anna");
        await EventAsync(running, At("08:00"), At("12:00"));
        var fullId = await EventAsync(full, At("14:00", 7), places: 1);
        await driver.RegisterAsync("anna", fullId);
    }

    [Then(@"^""([^""]+)"" is not listed and ""([^""]+)"" is listed as fully booked$")]
    public async Task NotListedAndFull(string running, string full)
    {
        var page = await driver.PageAsync();
        await Expect(Item(page, full)).ToContainTextAsync(driver.Text("Home_Full"));
        await Expect(Item(page, running)).ToHaveCountAsync(0);
    }

    /// <summary>Tomorrow 13:00–15:00, with registration on, so the event would also be listed as open if it were not listed as responsible.</summary>
    [Given(@"^""(\w+)"" is responsible for ""([^""]+)"", which uses (\d+) instances of ""([^""]+)""$")]
    public async Task Responsible(string userName, string name, int instances, string resource)
    {
        await UserAsync(userName);
        await ResourceAsync(resource, instances);
        _event = await driver.CreateEventAsync(new EventInput(name, null, At("13:00", 1), At("15:00", 1), null, null, driver.User(userName).Id,
            [new EventResourceInput(driver.Resource(resource), EventResourceMode.Use, instances)], new EventRegistrationInput(true)));
    }

    /// <summary>Tomorrow 13:00–15:00.</summary>
    [Given(@"^""(\w+)"" is responsible for ""([^""]+)"", which has registration off and uses no resources$")]
    public async Task ResponsibleWithoutRegistration(string userName, string name)
    {
        await UserAsync(userName);
        _event = await driver.CreateEventAsync(new EventInput(name, null, At("13:00", 1), At("15:00", 1), null, null, driver.User(userName).Id, [],
            EventRegistrationInput.Off));
    }

    [Then(@"^""([^""]+)"" is listed(?: once,)? as an event ""\w+"" is responsible for$")]
    public async Task ListedAsResponsible(string name)
    {
        var item = Item(await driver.PageAsync(), name);
        await Expect(item).ToHaveCountAsync(1);
        await Expect(item).ToHaveAttributeAsync("data-kind", nameof(AgendaKind.Responsible));
        await Expect(item.GetByRole(AriaRole.Link)).ToHaveAttributeAsync("href", $"events/{_event}");
        await Expect(item).ToContainTextAsync(driver.Text("Home_Kind_Responsible"));
    }

    [Then(@"^no booking of ""([^""]+)"" is listed$")]
    public async Task NoBookingListed(string resource)
    {
        var page = await driver.PageAsync();
        await Expect(Items(page).First).ToBeVisibleAsync();
        await Expect(Items(page).Filter(new() { HasText = resource })).ToHaveCountAsync(0);
        await Expect(page.Locator($"[data-testid='agenda-item'][data-kind='{nameof(AgendaKind.Booking)}']")).ToHaveCountAsync(0);
    }

    [Given(@"^""(\w+)"" booked ""([^""]+)"" for ""(\w+)"" tomorrow$")]
    public async Task BookedFor(string staff, string resource, string userName)
    {
        await driver.CreateUserAsync(staff, [Permissions.BookResources, Permissions.BookForOthers], act: false);
        await UserAsync(userName);
        await ResourceAsync(resource);
        _bookingStart = At("13:00", 1);
        await driver.BookAsync(userName, resource, _bookingStart, At("14:00", 1), bookedBy: staff);
    }

    [Given(@"^""([^""]+)"" for all signed-in users and ""([^""]+)"" for role ""([^""]+)"", both next week$")]
    public async Task OpenAndRestricted(string open, string restricted, string role)
    {
        var roleId = await driver.RoleAsync(role);
        await EventAsync(open, At("14:00", 7));
        await EventAsync(restricted, At("10:00", 8), registration: new EventRegistrationInput(true, EventRegistrationAccess.Roles, [roleId]));
    }

    [Then(@"^only ""([^""]+)"" is listed$")]
    public async Task OnlyListed(string name)
    {
        var page = await driver.PageAsync();
        await Expect(Items(page).Locator("a")).ToHaveTextAsync([name]);
    }

    [Then(@"^the button ""([^""]+)"" and the heading ""([^""]+)"" are shown$")]
    public async Task ButtonAndHeading(string button, string heading)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("home-actions").GetByRole(AriaRole.Link, new() { Name = button, Exact = true })).ToBeVisibleAsync();
        await Expect(NavigationSteps.Content(page).GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true })).ToBeVisibleAsync();
    }

    private DateTime At(string time, int offset = 0) => driver.Day(offset, 0) + TimeSpan.Parse(time);

    private static ILocator Items(IPage page) => page.GetByTestId("home-agenda").GetByTestId("agenda-item");

    private static ILocator Item(IPage page, string title) =>
        Items(page).Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = title, Exact = true }) });

    /// <summary>Items listed under the day of <paramref name="day"/>.</summary>
    private ILocator DayItems(IPage page, DateTime day) =>
        page.GetByTestId("home-agenda").GetByText(day.ToString("D", driver.Culture), new() { Exact = true })
            .Locator("xpath=ancestor::div[1]").GetByTestId("agenda-item");

    private async Task UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }
    }

    private async Task ResourceAsync(string name, int instances = 1)
    {
        if (driver.ResourceNames.Contains(name))
        {
            return;
        }

        var schedule = new OpeningHoursSchedule { Name = "Long days" };
        for (var day = DayOfWeek.Monday; day <= DayOfWeek.Friday; day++)
        {
            schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = day, StartMinute = 8 * 60, EndMinute = 20 * 60 });
        }

        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync(name, configure: r => (r.DefaultScheduleId, r.Instances) = (scheduleId, instances));
    }

    /// <summary>Event without resources, open for registration by all signed-in users unless <paramref name="registration"/> says otherwise.</summary>
    private async Task<int> EventAsync(string name, DateTime start, DateTime? end = null, int? places = null, EventRegistrationInput? registration = null) =>
        await driver.CreateEventAsync(new EventInput(name, null, start, end ?? start.AddHours(2), places, null, await driver.AdminIdAsync(), [],
            registration ?? new EventRegistrationInput(true)));
}
