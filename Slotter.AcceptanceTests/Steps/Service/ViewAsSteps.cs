using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.EventLog;
using Slotter.ViewAs;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Views as roles or users (view-as). A view lives in the sign-in cookie, so views are started by posting the start form over HTTP
/// with the browser's cookies (<see cref="ViewAsDriver"/>), and pages in a view are opened in the browser.
/// </summary>
[Binding]
[Scope(Feature = "view-as")]
public sealed class ViewAsSteps(SlotterDriver driver)
{
    private string? _startedAt;
    private int _startedBefore;

    /// <summary>The administrator who arranges the data acts as "an administrator".</summary>
    private async Task<string> AdminAsync()
    {
        await driver.AdministratorAsync();
        return SlotterDriver.AdminName;
    }

    private async Task<int> StartedEventsAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.EventLogEntries.CountAsync(e =>
            e.Type == EventTypes.Authentication.ViewAsRolesStarted || e.Type == EventTypes.Authentication.ViewAsUserStarted);
    }

    private async Task StartRolesAsync(string userName, string role, params string[] permissions)
    {
        var id = driver.HasRole(role) ? driver.RoleId(role) : await driver.CreateRoleAsync(role, permissions.Select(SlotterDriver.Permission).ToList());
        _startedBefore = await StartedEventsAsync();
        _startedAt = await driver.PostStartAsync(userName, ViewEndpoints.KindRoles, [id]);
    }

    private async Task StartUserAsync(string userName, string viewed)
    {
        var id = await driver.AccountAsync(viewed);
        _startedBefore = await StartedEventsAsync();
        _startedAt = await driver.PostStartAsync(userName, ViewEndpoints.KindUser, viewedUserId: id);
    }

    // --- Permissions and eligibility ---

    [Given(@"^""(\w+)"" holds ""([^""]+)"" but not ""([^""]+)""$")]
    public Task HoldsButNot(string userName, string held, string notHeld) =>
        driver.CreateUserAsync(userName, [SlotterDriver.Permission(held)], act: false);

    [Given(@"^""(\w+)"" holds every permission through a custom role but is not a member of `Administrator`$")]
    public Task HoldsEveryPermission(string userName) => driver.CreateUserAsync(userName, [.. Permissions.All], act: false);

    [When(@"^""(\w+)"" starts a view as role ""([^""]+)""$")]
    public Task StartsRoleView(string userName, string role) => StartRolesAsync(userName, role);

    [When(@"^""(\w+)"" starts a view as role ""([^""]+)"", which holds ""([^""]+)""$")]
    public Task StartsRoleViewWithPermission(string userName, string role, string permission) => StartRolesAsync(userName, role, permission);

    [When(@"^""(\w+)"" starts a view as administrator ""(\w+)""$")]
    public async Task StartsAdministratorView(string userName, string viewed)
    {
        await driver.MakeAdministratorAsync(viewed);
        await StartUserAsync(userName, viewed);
    }

    [When(@"^the administrator starts a view as role ""([^""]+)""$")]
    public async Task AdministratorStartsRoleView(string role) => await StartRolesAsync(await AdminAsync(), role);

    [When(@"^an administrator starts a view as ""(\w+)""$")]
    public async Task AdministratorStartsUserView(string viewed) => await StartUserAsync(await AdminAsync(), viewed);

    [Given(@"^the account ""(\w+)"" is deactivated$")]
    public async Task Deactivated(string userName)
    {
        await driver.AccountAsync(userName);
        await driver.UpdateUserAsync(userName, u => u.IsDeactivated = true);
    }

    [Given(@"^""(\w+)"" holds ""([^""]+)"" and is (a|not a) member of role ""([^""]+)"", which holds no permission$")]
    public async Task MemberOfRoleWithoutPermissions(string userName, string permission, string membership, string role)
    {
        await driver.CreateUserAsync(userName, [SlotterDriver.Permission(permission)], act: false);
        await driver.CreateRoleAsync(role, [], membership == "a" ? [userName] : []);
    }

    [Given(@"^""(\w+)"" holds ""([^""]+)"" and ""(\w+)"" is a member of role ""([^""]+)"", which holds no permission$")]
    public async Task OtherMemberOfRole(string userName, string permission, string member, string role)
    {
        await driver.CreateUserAsync(userName, [SlotterDriver.Permission(permission)], act: false);
        await driver.CreateRoleAsync(role, [], member);
    }

    [When(@"^""(\w+)"" starts a view as ""(\w+)""$")]
    public Task StartsUserView(string userName, string viewed) => StartUserAsync(userName, viewed);

    [Then(@"^the view is started$")]
    public async Task Started()
    {
        Assert.Equal("/", _startedAt);
        Assert.Equal(_startedBefore + 1, await StartedEventsAsync());
    }

    [Then(@"^the view is rejected$")]
    public async Task Rejected()
    {
        Assert.StartsWith("/view-as?error=", _startedAt);
        Assert.Equal(_startedBefore, await StartedEventsAsync());
    }

    // --- Arranged views ---

    [Given(@"^an administrator views Slotter as administrator ""(\w+)""$")]
    public async Task ViewsAsAdministrator(string viewed)
    {
        await driver.MakeAdministratorAsync(viewed);
        await driver.ViewAsUserAsync(await AdminAsync(), viewed);
    }

    [Given(@"^an administrator views Slotter as ""(\w+)""$")]
    public async Task ViewsAsUser(string viewed)
    {
        await driver.AccountAsync(viewed);
        await driver.ViewAsUserAsync(await AdminAsync(), viewed);
    }

    [Given(@"^an administrator views Slotter as ""(\w+)"", who may book ""([^""]+)""$")]
    public async Task ViewsAsUserWhoMayBook(string viewed, string resource)
    {
        await driver.CreateUserAsync(viewed, [Permissions.BookResources], act: false);
        await driver.CreateResourceAsync(resource);
        await driver.ViewAsUserAsync(await AdminAsync(), viewed);
    }

    [Given(@"^role ""([^""]+)"" holds ""([^""]+)"" and role ""([^""]+)"" holds ""([^""]+)""$")]
    public async Task TwoRoles(string first, string firstPermission, string second, string secondPermission)
    {
        await driver.CreateRoleAsync(first, [SlotterDriver.Permission(firstPermission)]);
        await driver.CreateRoleAsync(second, [SlotterDriver.Permission(secondPermission)]);
    }

    [Given(@"^role ""([^""]+)"" holds ""([^""]+)"" but not ""([^""]+)""$")]
    public Task RoleHoldsButNot(string role, string held, string notHeld) => driver.CreateRoleAsync(role, [SlotterDriver.Permission(held)]);

    [Given(@"^an administrator views Slotter as roles? ((?:""[^""]+""(?: and )?)+)$")]
    public async Task ViewsAsRoles(string roles) =>
        await driver.ViewAsRolesAsync(await AdminAsync(), [.. Regex.Matches(roles, @"""([^""]+)""").Select(m => m.Groups[1].Value)]);

    /// <summary>The role may book, and another resource is offered, so a missing "Laser cutter" is not an empty page.</summary>
    [Given(@"^an administrator views Slotter as role ""([^""]+)"", which does not grant access to ""([^""]+)""$")]
    public async Task ViewsAsRoleWithoutAccess(string role, string resource)
    {
        await driver.CreateRoleAsync(role, [Permissions.BookResources]);
        await driver.CreateResourceAsync("Prusa MK4");
        await driver.ViewAsRolesAsync(await AdminAsync(), role);
    }

    [Given(@"^""(\w+)"" holds ""View as roles"" and ""Manage role members"" through role ""([^""]+)"" and views Slotter as role ""([^""]+)""$")]
    public async Task HoldsThroughRoleAndViews(string userName, string checkers, string role)
    {
        await driver.CreateRoleAsync(checkers, [Permissions.ViewAsRoles, Permissions.ManageRoleMembers], userName);
        await driver.ViewAsRolesAsync(userName, role);
    }

    // --- Pages and actions in a view ---

    [When(@"^the administrator opens `([^`]+)`$")]
    public async Task Opens(string path)
    {
        if (path == "/book" && driver.ResourceNames.Count == 0)
        {
            await driver.CreateResourceAsync("Prusa MK4");
        }

        await driver.GotoAsync(path);
    }

    [Then(@"^the page is shown$")]
    public async Task PageShown()
    {
        await driver.ExpectNoAccessDeniedAsync();
        await Expect((await driver.PageAsync()).GetByTestId("view-banner")).ToBeVisibleAsync();
    }

    [Then(@"^""([^""]+)"" is not offered$")]
    public async Task NotOffered(string resource)
    {
        var chips = (await driver.PageAsync()).GetByTestId("resource-chips");
        await Expect(chips.GetByText("Prusa MK4", new() { Exact = true })).ToBeVisibleAsync();
        await Expect(chips.GetByText(resource, new() { Exact = true })).ToHaveCountAsync(0);
    }

    [Given(@"^""(\w+)"" has a booking of ""([^""]+)"" tomorrow$")]
    public async Task HasBookingTomorrow(string userName, string resource)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        await driver.CreateResourceAsync(resource);
        await driver.BookAsync(userName, resource, driver.Day(1, 12), driver.Day(1, 13));
    }

    [Then(@"^the booking of ""(\w+)"" is listed$")]
    public async Task BookingListed(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText("Laser cutter").First).ToBeVisibleAsync();
        await Expect(page.GetByTestId("view-banner-name")).ToHaveTextAsync(driver.Text("ViewAs_Banner", userName));
    }

    [When(@"^the administrator books ""([^""]+)"" for tomorrow$")]
    public async Task Books(string resource)
    {
        var start = driver.Day(1, 12);
        var page = await driver.GotoAsync($"/book?resource={driver.Resource(resource)}&start={start:yyyy-MM-ddTHH:mm}&end={start.AddHours(1):yyyy-MM-ddTHH:mm}");
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Book_Save"), Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/bookings/\d+$"));
    }

    [Then(@"^""(\w+)"" has a booking of ""([^""]+)"" tomorrow$")]
    public async Task HasBooking(string userName, string resource)
    {
        await using var db = await driver.DbAsync();
        var userId = driver.User(userName).Id;
        var resourceId = driver.Resource(resource);
        var booking = await db.Bookings.SingleAsync(b => b.UserId == userId && b.ResourceId == resourceId);
        Assert.Equal(userId, booking.BookedById);
        Assert.True((booking.Start - driver.Day(1, 12)).Duration() < TimeSpan.FromHours(14), $"Booking starts {booking.Start}.");
    }

    [Then(@"^the hint that the page is not available while viewing as someone else is shown$")]
    public async Task NotAvailableHint() =>
        await Expect((await driver.PageAsync()).GetByTestId("view-as-not-available")).ToHaveTextAsync(driver.Text("ViewAs_NotAvailable"));

    [Then(@"^no data of ""(\w+)"" is shown on the page$")]
    public async Task NoData(string userName)
    {
        var page = await driver.PageAsync();
        await Expect(page).Not.ToHaveURLAsync(new Regex("/account/manage"));
        Assert.DoesNotContain($"{userName}@example.org", await page.ContentAsync());
    }

    // --- End of a view ---

    [When(@"^""View as roles"" is removed from ""([^""]+)"" and ""(\w+)"" then opens `([^`]+)`$")]
    public async Task PermissionRemoved(string role, string userName, string path)
    {
        await driver.SetRolePermissionsAsync(role, []);
        await driver.GotoAsync(path);
    }

    [Then(@"^the view has ended$")]
    public async Task ViewEnded()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByTestId("view-banner")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("view-ended")).ToBeVisibleAsync();
    }

    [When(@"^the administrator signs out$")]
    public async Task SignsOut()
    {
        var page = await driver.GotoAsync("/bookings");
        await page.Locator($".mud-appbar button[title='{driver.Text("UserMenu_Open")}']").ClickAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Nav_Logout") }).ClickAsync();
        await Expect(page).Not.ToHaveURLAsync(new Regex("/bookings$"));
    }

    [Then(@"^the visitor is not signed in$")]
    public async Task NotSignedIn()
    {
        var page = await driver.GotoAsync("/bookings");
        await Expect(page).ToHaveURLAsync(new Regex("/account/login"));
        await using var db = await driver.DbAsync();
        var ended = await db.EventLogEntries.Where(e => e.Type == EventTypes.Authentication.ViewEnded).SingleAsync();
        Assert.Equal(ViewEndReasons.SignedOut, ended.Details[EventDetailKeys.Reason]);
    }

    // --- Events ---

    [Then(@"^an Information event ""view started"" with the administrator as actor and affected user ""(\w+)"" is stored$")]
    public async Task StartedEvent(string userName)
    {
        Assert.Equal("/", _startedAt);
        await using var db = await driver.DbAsync();
        var entry = await db.EventLogEntries.SingleAsync(e => e.Type == EventTypes.Authentication.ViewAsUserStarted);
        Assert.Equal(EventLevel.Information, entry.Level);
        Assert.Equal(await driver.AdminIdAsync(), entry.ActorUserId);
        Assert.Equal(driver.User(userName).Id, entry.SubjectId);
    }
}
