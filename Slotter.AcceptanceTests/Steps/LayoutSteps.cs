using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.OpeningHours;
using Slotter.Users;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>Page header (title, user menu, language selection), save behavior of forms and midnight in times.</summary>
[Binding]
[Scope(Feature = "app-layout")]
public sealed class LayoutSteps(SlotterDriver driver)
{
    private const string AuthorizedUser = "authorized";
    private string? _name;
    private string? _schedule;
    private int? _bookingId;
    private DateTime _start;

    /// <summary>Only the title: whether the header shows the instance name has its own steps (<see cref="BrandingSteps"/>).</summary>
    [Then(@"^the tab title is ""([^""]+)""$")]
    public async Task TabTitle(string title) => await Expect(await driver.PageAsync()).ToHaveTitleAsync(title);

    [Given(@"^signed-in user ""(\w+)"" is named (\w+) (\w+)$")]
    public async Task SignedInUserNamed(string userName, string firstName, string lastName)
    {
        await driver.CreateUserAsync(userName, [Permissions.BookResources]);
        await driver.SetNameAsync(userName, firstName, lastName);
        await driver.SignInAsync(userName);
    }

    [When(@"^""(\w+)"" opens the user menu$")]
    public async Task UserOpensMenu(string userName)
    {
        await driver.SignInAsync(userName);
        await OpenUserMenuAsync(await driver.GotoAsync("/"));
    }

    [Then(@"^the page header shows ""([^""]+)"", the menu shows ""Profile"" and ""Log out"" and the navigation has no profile or log-out entry$")]
    public async Task SignedInMenu(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page.Locator(".mud-appbar").GetByText(name, new() { Exact = true })).ToBeVisibleAsync();
        await Expect(MenuEntry(page, driver.Text("UserMenu_Profile"))).ToBeVisibleAsync();
        await Expect(MenuEntry(page, driver.Text("Nav_Logout"))).ToBeVisibleAsync();
        var nav = page.Locator("#nav-drawer");
        await Expect(nav.GetByRole(AriaRole.Link).First).ToBeVisibleAsync();
        await Expect(nav.GetByText(driver.Text("UserMenu_Profile"), new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(nav.GetByText(driver.Text("Nav_Logout"), new() { Exact = true })).ToHaveCountAsync(0);
    }

    [When(@"^a visitor who is not signed in opens the user menu$")]
    public async Task VisitorOpensMenu() => await OpenUserMenuAsync(await driver.GotoAsync("/"));

    [Then(@"^it shows ""Log in"" and ""Register""$")]
    public async Task VisitorMenu()
    {
        var page = await driver.PageAsync();
        await Expect(MenuEntry(page, driver.Text("Nav_Login"))).ToBeVisibleAsync();
        await Expect(MenuEntry(page, driver.Text("Nav_Register"))).ToBeVisibleAsync();
    }

    [Then(@"^it shows ""Log in"" but not ""Register""$")]
    public async Task VisitorMenuWithoutRegister()
    {
        var page = await driver.PageAsync();
        await Expect(MenuEntry(page, driver.Text("Nav_Login"))).ToBeVisibleAsync();
        await Expect(MenuEntry(page, driver.Text("Nav_Register"))).ToHaveCountAsync(0);
    }

    [Then(@"^it shows ""Legal notice"" and ""Privacy policy"" but not ""Terms of use""$")]
    public async Task LegalNoticeAndPrivacyPolicy()
    {
        var page = await driver.PageAsync();
        await Expect(MenuEntry(page, driver.Text("Legal_LegalNotice"))).ToBeVisibleAsync();
        await Expect(MenuEntry(page, driver.Text("Legal_PrivacyPolicy"))).ToBeVisibleAsync();
        await Expect(MenuEntry(page, driver.Text("Legal_TermsOfUse"))).ToHaveCountAsync(0);
    }

    [Then(@"^it shows ""Legal notice""$")]
    public async Task LegalNotice() => await Expect(MenuEntry(await driver.PageAsync(), driver.Text("Legal_LegalNotice"))).ToBeVisibleAsync();

    /// <summary>Checks the entries once the menu shows "Log in", so an empty result does not come from a menu still opening.</summary>
    [Then(@"^it shows no ""Legal notice"", ""Privacy policy"" or ""Terms of use""$")]
    public async Task NoLegalDocuments()
    {
        var page = await driver.PageAsync();
        await Expect(MenuEntry(page, driver.Text("Nav_Login"))).ToBeVisibleAsync();
        foreach (var key in new[] { "Legal_LegalNotice", "Legal_PrivacyPolicy", "Legal_TermsOfUse" })
        {
            await Expect(MenuEntry(page, driver.Text(key))).ToHaveCountAsync(0);
        }
    }

    /// <summary>The sign-in page is static, so both menus are HTML popovers; the check opens them like on every other page.</summary>
    [Then(@"^the page header offers the user menu and the language selection like every other page$")]
    public async Task HeaderOnSignIn()
    {
        var page = await driver.PageAsync();
        await page.GetByTestId("user-menu-button").ClickAsync();
        await Expect(page.Locator("#user-menu").GetByRole(AriaRole.Link, new() { Name = driver.Text("Nav_Register") })).ToBeVisibleAsync();
        await page.Keyboard.PressAsync("Escape");
        await page.GetByTestId("language-menu-button").ClickAsync();
        await Expect(page.Locator("#language-menu").GetByRole(AriaRole.Link, new() { Name = driver.Text("Language_de") })).ToBeVisibleAsync();
    }

    [When(@"^a user on `([^`]+)` chooses ""([^""]+)""$")]
    public async Task UserChoosesLanguage(string path, string language)
    {
        await driver.EnsureUserAsync(AuthorizedUser, [.. Permissions.All]);
        await driver.SignInAsync(AuthorizedUser);
        var page = await driver.GotoAsync(path);
        await page.Locator($".mud-appbar button[title='{driver.Text("Language_Switch")}']").ClickAsync();
        await page.GetByRole(AriaRole.Menuitem).Filter(new() { HasText = language }).ClickAsync();
    }

    [Then(@"^`/resources` is shown in German$")]
    public async Task ResourcesInGerman() => await ShownInGermanAsync("/resources", "Res_List_Title");

    // --- Language of signed-in users ---

    [Given(@"^""(\w+)"" has the preferred language (English|German)$")]
    public async Task PreferredLanguage(string userName, string language)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SetPreferredCultureAsync(userName, SlotterDriver.CultureOf(language));
    }

    /// <summary>Applies to the browser opened by the next step; English is the default.</summary>
    [Given(@"^the UI language is English$")]
    public void UiEnglish() => driver.Locale = "en-US";

    /// <summary>The other browser is an HTTP client that signs in and chooses the language like the static language menu.</summary>
    [Given(@"^""(\w+)"" chose ""Deutsch"" in the language selection in one browser$")]
    public async Task ChoseGermanInOtherBrowser(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.AdministratorAsync();
        using var browser = new AccountClient(driver);
        Assert.True((await browser.SignInAsync(userName, SlotterDriver.Password)).SignedIn);
        Assert.Equal(System.Net.HttpStatusCode.Redirect, (await browser.GetAsync("/culture/set?culture=de&redirectUri=%2F")).StatusCode);
    }

    [When(@"^""(\w+)"" opens `/bookings` in another browser$")]
    public async Task OpensBookingsInOtherBrowser(string userName)
    {
        await driver.SignInAsync(userName);
        await driver.GotoAsync("/bookings");
    }

    [Then(@"^`/bookings` is shown in German$")]
    public async Task BookingsInGerman() => await ShownInGermanAsync("/bookings", "MyBookings_Title");

    [Given(@"^""(\w+)"" chose ""Deutsch"" in the language selection$")]
    public async Task ChoseGerman(string userName)
    {
        await driver.EnsureUserAsync(userName, Permissions.BookResources);
        await driver.SignInAsync(userName);
        var page = await driver.GotoAsync("/");
        await page.Locator($".mud-appbar button[title='{driver.Text("Language_Switch")}']").ClickAsync();
        await page.GetByRole(AriaRole.Menuitem).Filter(new() { HasText = "Deutsch" }).ClickAsync();
        await driver.ExpectGermanAsync();
    }

    [When(@"^""(\w+)"" logs out$")]
    public async Task LogsOut(string userName)
    {
        var page = await driver.PageAsync();
        var logout = page.Locator(".mud-popover-open").GetByRole(AriaRole.Button, new() { Name = SlotterDriver.TextIn("de", "Nav_Logout") });
        // The page reloads after the language change; a click before its circuit is connected does not open the menu, so open it again.
        for (var attempt = 0; attempt < 5 && !await logout.IsVisibleAsync(); attempt++)
        {
            await page.Locator($".mud-appbar button[title='{SlotterDriver.TextIn("de", "UserMenu_Open")}']").ClickAsync();
            await logout.WaitForAsync(new() { Timeout = 3000 }).ContinueWith(_ => { });
        }

        await logout.ClickAsync();
        await Expect(page.Locator(".mud-appbar").GetByText(SlotterDriver.TextIn("de", "Nav_Login"), new() { Exact = true }).First).ToBeVisibleAsync();
    }

    [Then(@"^the home page is shown in German$")]
    public async Task HomeInGerman()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/$"));
        await driver.ExpectGermanAsync();
    }

    [When(@"^a visitor on the registration page chooses ""([^""]+)"" in the language selection$")]
    public async Task VisitorChoosesLanguage(string language)
    {
        var page = await driver.GotoAsync("/account/register");
        await page.GetByTestId("language-menu-button").ClickAsync();
        await page.Locator("#language-menu").GetByRole(AriaRole.Link, new() { Name = language, Exact = true }).ClickAsync();
    }

    [Then(@"^the registration page is shown in German$")]
    public async Task RegistrationInGerman() => await ShownInGermanAsync("/account/register", "Register_Title");

    [When(@"^a user saves the resource group ""([^""]+)""$")]
    public async Task SavesGroup(string name)
    {
        _name = name;
        // A group needs default opening hours; the form preselects the only ones.
        await driver.ScheduleAsync();
        var page = await OpenAsAuthorizedAsync("/resource-groups/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Res_Form_Name")), name);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save") }).ClickAsync();
    }

    [Then(@"^the resource group list is shown with a success message$")]
    public async Task GroupListShown()
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resource-groups$"));
        await Expect(page.GetByText(driver.Text("Res_Form_Saved"), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Cell).Filter(new() { HasText = _name })).Not.ToHaveCountAsync(0);
    }

    [When(@"^a user creates the role ""([^""]+)""$")]
    public async Task CreatesRole(string name)
    {
        _name = name;
        var page = await OpenAsAuthorizedAsync("/roles/new");
        await SlotterDriver.FillAsync(page.GetByLabel(driver.Text("Role_Form_Name")), name);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Role_Form_Save") }).ClickAsync();
    }

    [Then(@"^the page of ""([^""]+)"" is shown with a success message$")]
    public async Task RolePageShown(string name)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/roles/(?!new$)[^/]+$"));
        await Expect(page.GetByText(driver.Text("Role_Form_Saved", name), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(page.GetByLabel(driver.Text("Role_Form_Name"))).ToHaveValueAsync(name);
    }

    [When(@"^a user saves a resource without name$")]
    public async Task SavesResourceWithoutName()
    {
        var page = await OpenAsAuthorizedAsync("/resources/new");
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save") }).ClickAsync();
    }

    /// <summary>The error message of the save shows first, so the check of the URL runs after the save was handled.</summary>
    [Then(@"^the form stays open with an error at the name$")]
    public async Task FormStaysOpen()
    {
        var page = await driver.PageAsync();
        var name = page.GetByLabel(driver.Text("Res_Form_Name"));
        await Expect(SlotterDriver.FieldError(page, name)).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/resources/new$"));
    }

    /// <summary>
    /// Waits in real time. Toasts hide through timers on the server (Interactive Server), which <c>page.Clock</c> does not reach,
    /// so a fast-forwarded browser clock would let the scenario pass with toasts.
    /// </summary>
    [When(@"^10 seconds pass$")]
    public async Task TenSecondsPass() => await (await driver.PageAsync()).WaitForTimeoutAsync(10_000);

    [Given(@"^a user saved the resource group ""([^""]+)""$")]
    public async Task SavedGroup(string name)
    {
        await SavesGroup(name);
        await GroupListShown();
    }

    [When(@"^the user dismisses the success message$")]
    public async Task DismissesMessage()
    {
        var page = await driver.PageAsync();
        await SlotterDriver.StatusMessages(page).GetByRole(AriaRole.Button).ClickAsync();
    }

    /// <summary>Opens the page through the app's router, as a link in the page does; a new page load would start without messages anyway.</summary>
    [When(@"^the user opens `([^`]+)`$")]
    public async Task UserOpens(string path)
    {
        var page = await driver.PageAsync();
        await page.EvaluateAsync("path => Blazor.navigateTo(path)", path);
        await Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(path) + "$"));
    }

    [Then(@"^no status message is shown$")]
    public async Task NoStatusMessage() =>
        await Expect(SlotterDriver.StatusMessages(await driver.PageAsync())).ToHaveCountAsync(0);

    [Then(@"^the error message is announced at once$")]
    public async Task ErrorAnnounced()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = driver.Text("Res_Form_HasErrors") })).ToHaveCountAsync(1);
    }

    [Then(@"^the focus stays on the save button$")]
    public async Task FocusOnSave() =>
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Form_Save") })).ToBeFocusedAsync();

    [Then(@"^the success message is announced without interrupting$")]
    public async Task SuccessAnnounced()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Status).Filter(new() { HasText = driver.Text("Res_Form_Saved") })).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Alert).Filter(new() { HasText = driver.Text("Res_Form_Saved") })).ToHaveCountAsync(0);
    }

    [Given(@"^""([^""]+)"" belongs to ""([^""]+)""$")]
    public async Task ResourceInGroup(string resource, string group)
    {
        var groupId = await driver.GroupAsync(group);
        await driver.CreateResourceAsync(resource, configure: r => r.GroupId = groupId);
    }

    [Given(@"^the group ""([^""]+)"" without resources$")]
    public async Task EmptyGroup(string group) => await driver.GroupAsync(group);

    /// <summary>
    /// Deletes through the confirmation dialog. Waits until the messages of this delete are shown: every shown set is rendered as
    /// new elements, so the messages of the previous delete leave the page first.
    /// </summary>
    [When(@"^the user deletes ""([^""]+)""$")]
    public async Task DeletesGroup(string group)
    {
        var page = await driver.PageAsync();
        if (!Regex.IsMatch(page.Url, "/resource-groups$"))
        {
            page = await OpenAsAuthorizedAsync("/resource-groups");
        }

        var messages = SlotterDriver.StatusMessages(page);
        var previous = await messages.ElementHandlesAsync();
        await ListSteps.Row(page, group).GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete") }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("Res_Delete"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
        foreach (var message in previous)
        {
            await message.WaitForElementStateAsync(ElementState.Hidden);
        }

        await Expect(messages).Not.ToHaveCountAsync(0);
    }

    [Then(@"^only the success message is shown$")]
    public async Task OnlySuccess()
    {
        var messages = SlotterDriver.StatusMessages(await driver.PageAsync());
        await Expect(messages).ToHaveCountAsync(1);
        await Expect(messages).ToHaveTextAsync(driver.Text("Res_Deleted", "Old machines"));
    }

    /// <summary>
    /// A low window, scrolled to the account actions below the form: the page area below the title is out of view, so only the
    /// app's scrolling brings an error there into view.
    /// </summary>
    [Given(@"^a user scrolled to the account actions on the page of ""(\w+)""$")]
    public async Task ScrolledToAccountActions(string userName)
    {
        await driver.CreateUserAsync(userName, [], act: false);
        var page = await OpenAsAuthorizedAsync($"/users/{driver.User(userName).Id}");
        await page.SetViewportSizeAsync(1280, 500);
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Deactivate"), Exact = true }).ScrollIntoViewIfNeededAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 4 })).Not.ToBeInViewportAsync();
    }

    [Given(@"^""(\w+)"" was deleted in the meantime$")]
    public async Task DeletedInTheMeantime(string userName)
    {
        var admin = await driver.AdminAsync();
        using var scope = driver.Server.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<UserAdminService>().DeleteAsync(admin, driver.User(userName).Id, false);
        Assert.True(result.Succeeded);
    }

    /// <summary>On the page that is open, without opening it again, so the scroll position stays.</summary>
    [When(@"^the user deactivates ""(\w+)"" and confirms$")]
    public async Task Deactivates(string userName)
    {
        var page = await driver.PageAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Deactivate"), Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text("User_Deactivate"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    [Then(@"^the error message is in view$")]
    public async Task ErrorInView()
    {
        var error = SlotterDriver.StatusMessages(await driver.PageAsync()).Filter(new() { HasText = driver.Text("User_Err_NotFound") });
        await Expect(error).ToBeInViewportAsync();
    }

    [Given(@"^a schedule open Friday (\d\d:\d\d) until the end of the day$")]
    public async Task ScheduleUntilMidnight(string start)
    {
        _schedule = "Friday evening";
        var schedule = new OpeningHoursSchedule { Name = _schedule };
        schedule.WeeklyWindows.Add(new WeeklyTimeWindow
        {
            DayOfWeek = DayOfWeek.Friday, StartMinute = (int)TimeSpan.Parse(start).TotalMinutes, EndMinute = 24 * 60,
        });
        await driver.CreateScheduleAsync(schedule);
    }

    [Then(@"^Friday shows ""([^""]+)""$")]
    public async Task FridayShows(string hours)
    {
        var page = await driver.PageAsync();
        var row = page.Locator("tbody tr").Filter(new() { HasText = _schedule });
        var friday = driver.Culture.DateTimeFormat.GetAbbreviatedDayName(DayOfWeek.Friday);
        await Expect(row.Locator($"td[data-label='{driver.Text("OH_Col_Hours")}']")).ToHaveTextAsync($"{friday} {hours}");
    }

    /// <summary>The resource opens Monday 08:00 until the end of the day; the booking belongs to "member1", "the user".</summary>
    [Given(@"^a booking Monday (\d\d:\d\d) until the end of the day$")]
    public async Task BookingUntilMidnight(string start)
    {
        var schedule = new OpeningHoursSchedule { Name = "Until midnight" };
        schedule.WeeklyWindows.Add(new WeeklyTimeWindow { DayOfWeek = DayOfWeek.Monday, StartMinute = 8 * 60, EndMinute = 24 * 60 });
        var scheduleId = await driver.CreateScheduleAsync(schedule);
        await driver.CreateResourceAsync("Laser cutter", configure: r => r.DefaultScheduleId = scheduleId);
        await driver.EnsureUserAsync("member1", Permissions.BookResources);
        _start = driver.Day(0, 0) + TimeSpan.Parse(start);
        _bookingId = await driver.BookAsync("member1", "Laser cutter", _start, driver.Day(1, 0));
    }

    [When(@"^the user opens the details page of the booking$")]
    public async Task OpensDetails()
    {
        await driver.SignInAsync("member1");
        await driver.GotoAsync($"/bookings/{_bookingId}");
    }

    /// <summary>The spec's date names a Monday; the check uses the app's Monday in the same format.</summary>
    [Then(@"^the interval reads ""(\w+), (\d+\. \w+ \d{4}), (\d\d:\d\d)–(\d\d:\d\d)""$")]
    public async Task IntervalReads(string weekday, string date, string start, string end)
    {
        var de = CultureInfo.GetCultureInfo("de-DE");
        var specDay = DateTime.ParseExact(date, "d. MMMM yyyy", de);
        Assert.Equal(DayOfWeek.Monday, specDay.DayOfWeek);
        Assert.Equal(de.DateTimeFormat.GetDayName(DayOfWeek.Monday), weekday);
        Assert.Equal(start, _start.ToString("HH:mm"));
        var expected = $"{weekday}, {_start.ToString("d. MMMM yyyy", de)}, {start}–{end}";
        await Expect((await driver.PageAsync()).GetByText(expected, new() { Exact = true })).ToBeVisibleAsync();
    }

    // --- Prices with unit ---

    [Given(@"^""([^""]+)"" with price (\d+\.\d\d) per (hour|day)$")]
    public async Task ResourceWithPrice(string resource, decimal price, string unit) =>
        await driver.CreateResourceAsync(resource, configure: r => (r.Price, r.PriceUnit) = (price, Patterns.PriceUnit(unit)));

    [Then(@"^the price of ""([^""]+)"" reads ""([^""]+)""$")]
    public async Task PriceReads(string resource, string text) =>
        await Expect(ListSteps.Row(await driver.PageAsync(), resource).Locator($"td[data-label='{driver.Text("Res_Col_Price")}']"))
            .ToHaveTextAsync(text);

    /// <summary>The resource has the price per day; an adding value "Thread" brings the price per hour. The booking belongs to "member1".</summary>
    [Given(@"^a booking of ""([^""]+)"" with (\d+\.\d\d) per hour and (\d+\.\d\d) per day$")]
    public async Task BookingWithPrices(string resource, decimal perHour, decimal perDay)
    {
        var option = await driver.OptionAsync("Material", new ResourceOptionValue { Name = "Thread", Price = perHour });
        await driver.CreateResourceAsync(resource, configure: r =>
        {
            (r.Price, r.PriceUnit) = (perDay, PriceUnit.Day);
            r.Options = [new ResourceOptionAssignment { OptionId = option }];
        });
        await driver.EnsureUserAsync("member1", Permissions.BookResources);
        await using var db = await driver.DbAsync();
        var thread = db.ResourceOptionValues.Single(v => v.OptionId == option).Id;
        _bookingId = await driver.BookAsync("member1", resource, driver.Day(1, 13), driver.Day(1, 14), valueIds: [thread]);
    }

    [Then(@"^the price reads ""([^""]+)""$")]
    public async Task BookingPriceReads(string text) =>
        await Expect((await driver.PageAsync()).GetByRole(AriaRole.Cell, new() { Name = text, Exact = true })).ToBeVisibleAsync();

    private async Task<IPage> OpenAsAuthorizedAsync(string path)
    {
        await driver.EnsureUserAsync(AuthorizedUser, [.. Permissions.All]);
        await driver.SignInAsync(AuthorizedUser);
        return await driver.GotoAsync(path);
    }

    private async Task OpenUserMenuAsync(IPage page) =>
        await page.Locator($".mud-appbar button[title='{driver.Text("UserMenu_Open")}']").ClickAsync();

    private static ILocator MenuEntry(IPage page, string text) =>
        page.Locator(".mud-popover-open").GetByText(text, new() { Exact = true });

    private async Task ShownInGermanAsync(string path, string titleKey)
    {
        var page = await driver.PageAsync();
        await driver.ExpectGermanAsync();
        await Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(path) + "$"));
        await Expect(page).ToHaveTitleAsync(new Regex("^" + Regex.Escape(SlotterDriver.TextIn("de", titleKey)) + " \\| "));
    }
}
