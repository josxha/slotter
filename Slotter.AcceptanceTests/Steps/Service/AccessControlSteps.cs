using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Events;
using Slotter.Users;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Roles and permissions through <see cref="RoleService"/> and <see cref="PermissionStore"/>; account creation through the services
/// sign-in and registration use. Page access and the redirect after sign-in act through the browser.
/// </summary>
[Binding]
[Scope(Feature = "access-control")]
public sealed class AccessControlSteps(SlotterDriver driver, ScenarioContext scenario)
{
    private readonly List<RoleResult> _results = [];
    private readonly List<UserResult> _userResults = [];
    private IReadOnlySet<string>? _permissions;
    private string? _role;

    // --- Helpers ---

    private T Service<T>(IServiceScope scope) where T : notnull => scope.ServiceProvider.GetRequiredService<T>();

    private async Task<RoleResult> RolesAsync(Func<RoleService, Task<RoleResult>> action)
    {
        var result = await driver.WithAsync(action);
        _results.Add(result);
        return result;
    }

    private async Task<RoleResult> SaveRoleAsync(ClaimsPrincipal actor, string? id, string name, params string[] permissions) =>
        await RolesAsync(s => s.SaveAsync(actor, id, name, permissions));

    private async Task<string> UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, permissions, act: false);
        }

        return driver.User(userName).Id;
    }

    private Task<IReadOnlySet<string>> PermissionsOfAsync(string userName) =>
        driver.WithAsync<PermissionStore, IReadOnlySet<string>>(s => s.GetPermissionsAsync(driver.User(userName).Id));

    private async Task<bool> HoldsAsync(string userName, string roleId)
    {
        await using var db = await driver.DbAsync();
        var userId = driver.User(userName).Id;
        return await db.UserRoles.AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId);
    }

    private void ExpectRejected(string? code = null)
    {
        Assert.NotEmpty(_results);
        Assert.All(_results, r =>
        {
            Assert.False(r.Succeeded, "The change was saved.");
            if (code is not null)
            {
                Assert.Contains(code, r.Errors);
            }
        });
    }

    private static string AdministratorId => BuiltInRoles.AdministratorId;

    // --- Catalog and roles ---

    /// <summary>The permissions the specs define, as they name them.</summary>
    private static readonly string[] SpecPermissions =
    [
        "Manage opening hours", "Manage roles", "Manage role members", "View event log", "Manage users", "Manage resources", "Book resources", "Book for others",
        "Book without access", "View bookings", "Complete bookings", "Manage blocks", "Manage events", "Clean up data", "Manage announcements",
        "Ignore buffer times", "Ignore minimum duration", "Ignore booking horizon", "Manage backups", "Restore backups", "Manage email templates", "Manage event templates", "View statistics",
        "Create budgets", "Manage budgets", "Allow budget overdrafts", "View as roles", "View as users", "Manage wiki", "Manage wallets", "Create projects", "Moderate projects",
        "Manage quizzes", "View quiz results",
    ];

    private IReadOnlyList<string>? _offered;

    [When(@"^an authorized user opens the permission selection of a role$")]
    public void OpensSelection() => _offered = Permissions.All;

    [Then(@"^every permission defined by the specs is offered, each with a description, and no other$")]
    public void EveryPermissionOffered()
    {
        Assert.Equal(SpecPermissions.Select(SlotterDriver.Permission).Order(), _offered!.Order());
        foreach (var permission in _offered!)
        {
            Assert.NotEqual($"Permission_{permission}_Description", driver.Text($"Permission_{permission}_Description"));
            Assert.NotEqual($"Permission_{permission}_Description", SlotterDriver.TextIn("de", $"Permission_{permission}_Description"));
        }
    }

    [When(@"^a role ""([^""]+)"" with permission ""([^""]+)"" is created$")]
    public async Task RoleCreated(string name, string permission)
    {
        var result = await SaveRoleAsync(await driver.AdministratorAsync(), null, name, SlotterDriver.Permission(permission));
        _role = result.Id;
    }

    [Then(@"^the role exists with exactly that permission$")]
    public async Task RoleExists()
    {
        Assert.True(_results.Single().Succeeded);
        var role = await driver.WithAsync<RoleService, RoleDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), _role!));
        Assert.Equal("Student assistant", role!.Name);
        Assert.Equal([Permissions.ManageOpeningHours], role.Permissions);
    }

    [Given(@"^a role ""([^""]+)""$")]
    public async Task ARole(string name) => await driver.CreateRoleAsync(name, []);

    [When(@"^a role ""([^""]+)"" is created or another role is renamed to it$")]
    public async Task CreatedOrRenamed(string name)
    {
        var admin = await driver.AdministratorAsync();
        await SaveRoleAsync(admin, null, name);
        var other = await driver.CreateRoleAsync("Other", []);
        await SaveRoleAsync(admin, other, name);
    }

    [Then(@"^the change is rejected with a message that the name is already in use$")]
    public void NameInUse() => ExpectRejected(RoleIssueCodes.NameInUse);

    [When(@"^a role is saved with a name that is empty or only whitespace$")]
    public async Task EmptyName()
    {
        var admin = await driver.AdministratorAsync();
        await SaveRoleAsync(admin, null, "");
        await SaveRoleAsync(admin, null, "   ");
    }

    [Then(@"^the change is rejected with a message that the name is required$")]
    public void NameRequired() => ExpectRejected(RoleIssueCodes.NameRequired);

    // --- Assignment ---

    [Given(@"^role ""(\w+)"" with ""([^""]+)"" and role ""(\w+)"" with ""([^""]+)""$")]
    public async Task TwoRoles(string first, string firstPermission, string second, string secondPermission)
    {
        await driver.CreateRoleAsync(first, [SlotterDriver.Permission(firstPermission)]);
        await driver.CreateRoleAsync(second, [SlotterDriver.Permission(secondPermission)]);
    }

    [When(@"^a user holds ""(\w+)"" and ""(\w+)""$")]
    public async Task HoldsBoth(string first, string second)
    {
        await UserAsync("anna");
        await driver.AddToRoleAsync("anna", first);
        await driver.AddToRoleAsync("anna", second);
        _permissions = await PermissionsOfAsync("anna");
    }

    [Then(@"^the user has both permissions$")]
    public void BothPermissions() => Assert.Equal([Permissions.ManageOpeningHours, Permissions.ManageRoles], _permissions!.Order());

    [When(@"^a signed-in user holds no other role$")]
    public async Task NoOtherRole()
    {
        await UserAsync("anna");
        _permissions = await PermissionsOfAsync("anna");
    }

    [Then(@"^the user has no permission$")]
    public void NoPermission() => Assert.Empty(_permissions!);

    [Then(@"^the user has exactly ""([^""]+)""$")]
    public void Exactly(string permission) => Assert.Equal([SlotterDriver.Permission(permission)], _permissions!);

    // --- Immediate effect (browser) ---

    [Given(@"^a signed-in user who holds the only role with ""([^""]+)""$")]
    public async Task SignedInWithRole(string permission)
    {
        await driver.CreateRoleAsync("Openers", [SlotterDriver.Permission(permission)], AccountSteps.DefaultUser);
        await driver.SignInAsync(AccountSteps.DefaultUser);
        await driver.GotoAsync("/opening-hours");
        await driver.ExpectNoAccessDeniedAsync();
    }

    [When(@"^that permission is removed from the role and the user then opens `([^`]+)`$")]
    public async Task PermissionRemoved(string path)
    {
        await driver.SetRolePermissionsAsync("Openers", []);
        await driver.GotoAsync(path);
    }

    [When(@"^a role with ""([^""]+)"" is assigned to the user and the user reloads the page$")]
    public async Task RoleAssigned(string permission)
    {
        await driver.SignInAsync(AccountSteps.DefaultUser);
        await driver.GotoAsync("/");
        await driver.CreateRoleAsync("Openers", [SlotterDriver.Permission(permission)], AccountSteps.DefaultUser);
        // Reloading through GotoAsync waits until the navigation menu is interactive before the Then step clicks the entry.
        await driver.GotoAsync("/");
    }

    [Then(@"^the navigation shows the opening hours entry and the page opens$")]
    public async Task EntryAndPage()
    {
        var page = await driver.PageAsync();
        var entry = NavigationSteps.NavLink(page, "Opening hours");
        await Expect(entry).ToBeVisibleAsync();
        await entry.ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/opening-hours$"));
        await driver.ExpectNoAccessDeniedAsync();
    }

    // --- Administrator role ---

    private bool _newPermission;

    [When(@"^a release adds a permission to the catalog$")]
    public async Task NewPermission()
    {
        var admin = await driver.AdministratorAsync();
        _newPermission = await driver.WithAsync<PermissionStore, bool>(s =>
            s.HasPermissionAsync(admin.FindFirstValue(ClaimTypes.NameIdentifier)!, "FuturePermission"));
    }

    [Then(@"^members of `Administrator` have it without any change to the role$")]
    public void AdministratorsHaveIt() => Assert.True(_newPermission);

    [When(@"^someone tries to delete or rename `Administrator`$")]
    public async Task DeleteOrRename()
    {
        var admin = await driver.AdministratorAsync();
        await RolesAsync(s => s.DeleteAsync(admin, AdministratorId));
        await SaveRoleAsync(admin, AdministratorId, "Admins", [.. Permissions.All]);
    }

    [When(@"^someone tries to delete or rename `Signed-in users`, or to add or remove a member$")]
    public async Task ChangeSignedInUsers()
    {
        var admin = await driver.AdministratorAsync();
        var anna = await UserAsync("anna");
        await RolesAsync(s => s.DeleteAsync(admin, BuiltInRoles.SignedInUsersId));
        await SaveRoleAsync(admin, BuiltInRoles.SignedInUsersId, "Everyone");
        await RolesAsync(s => s.AddMemberAsync(admin, BuiltInRoles.SignedInUsersId, anna));
        await RolesAsync(s => s.RemoveMemberAsync(admin, BuiltInRoles.SignedInUsersId, anna));
    }

    [Then(@"^the change is rejected$")]
    public void Rejected()
    {
        ExpectRejected();
        Assert.All(_results, r => Assert.True(r.Errors.Any(e => e is RoleIssueCodes.BuiltInRole or RoleIssueCodes.ImplicitMembers), string.Join(", ", r.Errors)));
    }

    // --- Role for signed-in users ---

    private BookingResult? _booking;

    [Given(@"^""([^""]+)"" is bookable by all signed-in users$")]
    public Task BookableByAll(string resource) => driver.CreateResourceAsync(resource);

    [Given(@"^""(\w+)"" registered a local account and holds no other role$")]
    public async Task RegisteredWithoutRole(string userName) => await UserAsync(userName);

    [When(@"^""(\w+)"" books ""([^""]+)"" for herself$")]
    public Task BooksForHerself(string userName, string resource) => BookAsync(userName, resource);

    [When(@"^""(\w+)"", who does not hold ""\w+"", books ""([^""]+)"" for herself$")]
    public async Task BooksWithoutRole(string userName, string resource)
    {
        await UserAsync(userName);
        await BookAsync(userName, resource);
    }

    private async Task BookAsync(string userName, string resource)
    {
        var request = new BookingRequest(driver.User(userName).Id, driver.Day(0, 13), driver.Day(0, 14), driver.Resource(resource), []);
        _booking = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(userName), request));
    }

    [Then(@"^the booking is saved$")]
    public void BookingSaved() => Assert.True(_booking!.Succeeded, string.Join(", ", _booking.Problems.Select(p => p.Code)));

    [Then(@"^the booking is rejected$")]
    public void BookingRejected() => Assert.False(_booking!.Succeeded, "The booking was saved.");

    [When(@"^""(\w+)"" signs in through OIDC for the first time and another account exists$")]
    public async Task OidcWithOtherAccount(string userName)
    {
        await driver.AdministratorAsync();
        await OidcFirst(userName);
        await driver.AddExistingUserAsync(userName);
    }

    [Then(@"^""(\w+)"" has ""([^""]+)""$")]
    public async Task Has(string userName, string permission) => Assert.Contains(SlotterDriver.Permission(permission), await PermissionsOfAsync(userName));

    [When(@"^a new installation is set up or an existing one is updated$")]
    public Task Installed() => driver.AdministratorAsync();

    [Then(@"^`Signed-in users` exists and holds no permission$")]
    public async Task SignedInUsersEmpty()
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(Roles.SignedInUsers, await db.Roles.Where(r => r.Id == BuiltInRoles.SignedInUsersId).Select(r => r.Name).SingleAsync());
        Assert.False(await db.RoleClaims.AnyAsync(c => c.RoleId == BuiltInRoles.SignedInUsersId));
    }

    // --- At least one administrator ---

    [When(@"^that member is removed from the role$")]
    public async Task OnlyMemberRemoved()
    {
        var admin = await driver.AdministratorAsync();
        await RolesAsync(s => s.RemoveMemberAsync(admin, AdministratorId, admin.FindFirstValue(ClaimTypes.NameIdentifier)!));
    }

    [Then(@"^the change is rejected with a message that at least one administrator is required$")]
    public void LastAdministrator()
    {
        Assert.All(_results, r => Assert.Contains(RoleIssueCodes.LastAdministrator, r.Errors));
        Assert.All(_userResults, r => Assert.Contains(r.Issues, e => e.Code == UserIssueCodes.LastAdministrator));
        Assert.True(_results.Count + _userResults.Count > 0);
    }

    [Given(@"^`Administrator` has the active member ""(\w+)"" and the deactivated member ""(\w+)""$")]
    public async Task ActiveAndDeactivated(string active, string deactivated)
    {
        var admin = await driver.AdministratorAsync();
        foreach (var name in new[] { active, deactivated })
        {
            await UserAsync(name);
            Assert.True((await driver.WithAsync<RoleService, RoleResult>(s => s.AddMemberAsync(admin, AdministratorId, driver.User(name).Id))).Succeeded);
        }

        await driver.UpdateUserAsync(deactivated, u => u.IsDeactivated = true);
        var setupAdmin = admin.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var removed = await driver.WithAsync<RoleService, RoleResult>(s => s.RemoveMemberAsync(driver.Principal(active), AdministratorId, setupAdmin));
        Assert.True(removed.Succeeded, string.Join(", ", removed.Errors));
    }

    [When(@"^""(\w+)"" is removed from the role or her account is deleted$")]
    public async Task RemovedOrDeleted(string userName)
    {
        var id = driver.User(userName).Id;
        await RolesAsync(s => s.RemoveMemberAsync(driver.Principal(userName), AdministratorId, id));
        _userResults.Add(await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteOwnAccountAsync(id)));
    }

    [Given(@"^`Administrator` has two active members$")]
    public async Task TwoAdministrators()
    {
        var admin = await driver.AdministratorAsync();
        await driver.CreateRoleAsync("Log readers", [Permissions.ViewEventLog], "anna");
        Assert.True((await driver.WithAsync<RoleService, RoleResult>(s => s.AddMemberAsync(admin, AdministratorId, driver.User("anna").Id))).Succeeded);
    }

    [When(@"^one of them removes themselves from the role$")]
    public async Task RemovesThemselves() =>
        await RolesAsync(s => s.RemoveMemberAsync(driver.Principal("anna"), AdministratorId, driver.User("anna").Id));

    [Then(@"^the change is saved and the user loses all permissions not granted by other roles$")]
    public async Task SavedAndLost()
    {
        Assert.True(_results.Single().Succeeded, string.Join(", ", _results.Single().Errors));
        Assert.Equal([Permissions.ViewEventLog], await PermissionsOfAsync("anna"));
    }

    // --- Passing on permissions ---

    [Given(@"^""(\w+)"" holds ""Manage role members"" through role ""([^""]+)"" and is not an administrator$")]
    public async Task RoleManager(string userName, string role)
    {
        await driver.CreateRoleAsync(role, [Permissions.ManageRoleMembers], userName);
        await UserAsync("anna");
        var admin = await driver.AdministratorAsync();
        await driver.WithAsync<RoleService, RoleResult>(s => s.AddMemberAsync(admin, AdministratorId, driver.User("anna").Id));
    }

    [When(@"^""(\w+)"" adds themselves to `Administrator` or removes an administrator$")]
    public async Task AddsSelfOrRemoves(string userName)
    {
        await RolesAsync(s => s.AddMemberAsync(driver.Principal(userName), AdministratorId, driver.User(userName).Id));
        await RolesAsync(s => s.RemoveMemberAsync(driver.Principal(userName), AdministratorId, driver.User("anna").Id));
    }

    [Then(@"^the change is rejected with a message that the user does not hold all permissions of the role$")]
    public async Task NotAllPermissions()
    {
        Assert.All(_results, r => Assert.True(r.Errors.Contains(RoleIssueCodes.MissingPermissions) || r.Errors.Contains(RoleIssueCodes.AdministratorsOnly),
            string.Join(", ", r.Errors)));
        Assert.False(await HoldsAsync("jdoe", AdministratorId));
        Assert.True(await HoldsAsync("anna", AdministratorId));
    }

    [When(@"^a member of `Administrator` adds ""(\w+)"" to `Administrator`$")]
    public async Task AdministratorAdds(string userName)
    {
        await UserAsync(userName);
        var admin = await driver.AdministratorAsync();
        await RolesAsync(s => s.AddMemberAsync(admin, AdministratorId, driver.User(userName).Id));
    }

    [Then(@"^""(\w+)"" holds `Administrator`$")]
    public async Task HoldsAdministrator(string userName)
    {
        Assert.All(_results, r => Assert.True(r.Succeeded));
        Assert.True(await HoldsAsync(userName, AdministratorId));
    }

    [Given(@"^""(\w+)"" holds ""Manage role members"" and ""View event log""$")]
    public Task HoldsTwo(string userName) => UserAsync(userName, Permissions.ManageRoleMembers, Permissions.ViewEventLog);

    [When(@"^""(\w+)"" adds ""(\w+)"" to role ""([^""]+)"" with only ""View event log""$")]
    public async Task AddsToRole(string actor, string userName, string role)
    {
        await UserAsync(userName);
        _role = await driver.CreateRoleAsync(role, [Permissions.ViewEventLog]);
        await RolesAsync(s => s.AddMemberAsync(driver.Principal(actor), _role, driver.User(userName).Id));
    }

    [Then(@"^""(\w+)"" holds ""([^""]+)""$")]
    public async Task HoldsRole(string userName, string role)
    {
        Assert.True(_results.Single().Succeeded, string.Join(", ", _results.Single().Errors));
        Assert.True(await HoldsAsync(userName, driver.RoleId(role)));
    }

    /// <summary>Role that the rejected member change of the When step targets.</summary>
    private string? _target;

    [Given(@"^""(\w+)"" holds ""Manage roles"" and ""Manage role members"" but not ""Manage opening hours""$")]
    public async Task HoldsRolesOnly(string userName)
    {
        await driver.CreateRoleAsync("Role managers", [Permissions.ManageRoles, Permissions.ManageRoleMembers], userName);
        await driver.CreateRoleAsync("Openers", [Permissions.ManageOpeningHours]);
        await UserAsync("ben");
    }

    [Given(@"^""(\w+)"" holds ""Manage roles"" but not ""Manage role members""$")]
    public async Task HoldsRolesWithoutMembers(string userName)
    {
        await driver.CreateRoleAsync("Role managers", [Permissions.ManageRoles], userName);
        await UserAsync("ben");
    }

    [When(@"^""(\w+)"" adds ""Manage opening hours"" to role ""([^""]+)"" or adds a member to a role with ""Manage opening hours""$")]
    public async Task GrantsNotHeld(string userName, string role)
    {
        var actor = driver.Principal(userName);
        await SaveRoleAsync(actor, driver.RoleId(role), role, Permissions.ManageRoles, Permissions.ManageOpeningHours);
        _target = driver.RoleId("Openers");
        await RolesAsync(s => s.AddMemberAsync(actor, _target, driver.User("ben").Id));
    }

    [When(@"^""(\w+)"" adds ""(\w+)"" to a role without permissions$")]
    public async Task AddsToPlainRole(string actor, string userName)
    {
        _target = await driver.CreateRoleAsync("Plain", []);
        await RolesAsync(s => s.AddMemberAsync(driver.Principal(actor), _target, driver.User(userName).Id));
    }

    [Then(@"^the change is rejected and nothing changes$")]
    public async Task NothingChanges()
    {
        ExpectRejected();
        Assert.DoesNotContain(Permissions.ManageOpeningHours, await PermissionsOfAsync("jdoe"));
        Assert.False(await HoldsAsync("ben", _target!));
    }

    [Given(@"^role ""(\w+)"" has ""Manage opening hours"" and ""(\w+)"" does not$")]
    public async Task StaffRole(string role, string userName)
    {
        await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours]);
        await UserAsync(userName, Permissions.ManageRoles);
    }

    [When(@"^""(\w+)"" deletes ""(\w+)""$")]
    public async Task UserDeletesRole(string userName, string role) =>
        await RolesAsync(s => s.DeleteAsync(driver.Principal(userName), driver.RoleId(role)));

    [Then(@"^the deletion is rejected$")]
    public async Task DeletionRejected()
    {
        ExpectRejected(RoleIssueCodes.MissingPermissions);
        await using var db = await driver.DbAsync();
        var id = driver.RoleId("Staff");
        Assert.True(await db.Roles.AnyAsync(r => r.Id == id));
    }

    // --- First account ---

    private readonly List<ApplicationUser> _created = [];

    [Given(@"^no user account exists$")]
    public async Task NoAccount()
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(0, await db.Users.CountAsync());
    }

    [When(@"^""(\w+)"" signs in through LDAP for the first time$")]
    public async Task LdapFirst(string userName)
    {
        using var scope = driver.Server.Services.CreateScope();
        var sync = ActivatorUtilities.CreateInstance<LdapUserSync>(scope.ServiceProvider);
        var user = await sync.CreateOrUpdateAsync(new LdapUserInfo(userName, "John", "Doe", $"{userName}@example.org", new Dictionary<string, string?>()));
        _created.Add(user!);
    }

    [When(@"^""(\w+)"" signs in through OIDC for the first time$")]
    public async Task OidcFirst(string userName)
    {
        using var scope = driver.Server.Services.CreateScope();
        var users = (SlotterUserManager)scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var sync = new OidcUserSync(users, scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), Options.Create(new OidcOptions()),
            scope.ServiceProvider.GetRequiredService<ILogger<OidcUserSync>>());
        var claims = new[]
        {
            new Claim("sub", "subject-1"), new Claim("preferred_username", userName), new Claim("email", $"{userName}@example.org"),
            new Claim("email_verified", "true"),
        };
        var result = await sync.CreateOrUpdateAsync("subject-1", new ClaimsPrincipal(new ClaimsIdentity(claims, "oidc")));
        Assert.NotNull(result.User);
        _created.Add(result.User);
    }

    [Then(@"^the account ""(\w+)"" is created and holds `Administrator`$")]
    public async Task CreatedAdministrator(string userName)
    {
        var user = Assert.Single(_created);
        Assert.Equal(userName, user.UserName);
        await using var db = await driver.DbAsync();
        Assert.True(await db.UserRoles.AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == AdministratorId));
    }

    private async Task<ApplicationUser> CreateAccountAsync(string userName)
    {
        using var scope = driver.Server.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", EmailConfirmed = true };
        var result = await users.CreateAsync(user, SlotterDriver.Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return user;
    }

    [When(@"^several accounts are created at the same time$")]
    public async Task Concurrent() =>
        _created.AddRange(await Task.WhenAll(Enumerable.Range(1, 5).Select(i => Task.Run(() => CreateAccountAsync($"user{i}")))));

    [Then(@"^exactly one of them holds `Administrator`$")]
    public async Task ExactlyOne()
    {
        await using var db = await driver.DbAsync();
        Assert.Equal(5, _created.Count);
        Assert.Equal(1, await db.UserRoles.CountAsync(ur => ur.RoleId == AdministratorId));
    }

    [Given(@"^one user account exists$")]
    public Task OneAccount() => driver.AdministratorAsync();

    [When(@"^""(\w+)"" registers a local account$")]
    public async Task Registers(string userName) => _created.Add(await CreateAccountAsync(userName));

    [Then(@"^""(\w+)"" holds no role$")]
    public async Task HoldsNoRole(string userName)
    {
        await using var db = await driver.DbAsync();
        var id = _created.Single(u => u.UserName == userName).Id;
        Assert.False(await db.UserRoles.AnyAsync(ur => ur.UserId == id));
    }

    [Given(@"^accounts exist and none holds `Administrator`$")]
    public async Task NoAdministrator()
    {
        await driver.AdministratorAsync();
        await UserAsync("anna");
        // An installation from before the administrator role: the rule "at least one administrator" did not exist yet.
        await using var db = await driver.DbAsync();
        await db.UserRoles.Where(ur => ur.RoleId == AdministratorId).ExecuteDeleteAsync();
    }

    [When(@"^a new account is created$")]
    public async Task NewAccount() => _created.Add(await CreateAccountAsync("ben"));

    [Then(@"^the new account holds no role$")]
    public Task NewHoldsNoRole() => HoldsNoRole("ben");

    // --- Delete a role ---

    [Given(@"^role ""([^""]+)"" with two members$")]
    public async Task RoleWithMembers(string role)
    {
        await driver.CreateRoleAsync("Log readers", [Permissions.ViewEventLog], "anna");
        await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours], "anna", "ben");
    }

    [When(@"^the role is deleted$")]
    public Task TheRoleDeleted() => RoleDeleted("Student assistant");

    [When(@"^the role ""([^""]+)"" is deleted$")]
    public async Task RoleDeleted(string role)
    {
        var admin = await driver.AdministratorAsync();
        await RolesAsync(s => s.DeleteAsync(admin, driver.RoleId(role)));
    }

    [Then(@"^the role no longer exists and neither member holds it$")]
    public async Task RoleGone()
    {
        Assert.True(_results.Single().Succeeded);
        await using var db = await driver.DbAsync();
        var id = driver.RoleId("Student assistant");
        Assert.False(await db.Roles.AnyAsync(r => r.Id == id));
        Assert.False(await db.UserRoles.AnyAsync(ur => ur.RoleId == id));
        Assert.Equal([Permissions.ViewEventLog], await PermissionsOfAsync("anna"));
    }

    [Given(@"^""([^""]+)"" is restricted to role ""(\w+)""$")]
    public async Task ResourceRestricted(string resource, string role)
    {
        await driver.CreateRoleAsync(role, []);
        await driver.CreateResourceAsync(resource, accessRoles: [role]);
    }

    [Given(@"^group ""([^""]+)"" is restricted to role ""(\w+)""$")]
    public async Task GroupRestricted(string group, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, []);
        var g = await driver.NewGroupAsync(group);
        (g.Defaults.BookableByAll, g.AccessRoles) = (false, [new Slotter.Bookables.ResourceGroupRole { RoleId = roleId }]);
        var result = await driver.WithAsync<Slotter.Bookables.ResourceGroupService, Slotter.Bookables.ResourceResult>(
            async s => await s.SaveAsync(await driver.AdministratorAsync(), g));
        Assert.True(result.Succeeded);
    }

    [Then(@"^the deletion is rejected with the message that ""([^""]+)"" uses ""([^""]+)""$")]
    public async Task UsedBy(string user, string role)
    {
        var result = _results.Single();
        Assert.Contains(RoleIssueCodes.RoleUsedByResource, result.Errors);
        Assert.Equal(user, result.Detail);
        await using var db = await driver.DbAsync();
        var id = driver.RoleId(role);
        Assert.True(await db.Roles.AnyAsync(r => r.Id == id));
    }

    [Given(@"^the value ""(\w+)"" of ""(\w+)"" is restricted to role ""([^""]+)""$")]
    public async Task ValueRestricted(string value, string option, string role)
    {
        var roleId = await driver.CreateRoleAsync(role, []);
        await driver.OptionAsync(option, new Slotter.Bookables.ResourceOptionValue
        {
            Name = value, Price = 3m, UsableByAll = false, Roles = [new Slotter.Bookables.ResourceOptionValueRole { RoleId = roleId }],
        });
    }

    // --- Device access through roles without permissions ---

    [Given(@"^""([^""]+)"" is restricted to role ""(\w+)"", ""\2"" holds no permission and ""(\w+)"" holds ""Manage role members"" but not ""\2""$")]
    public async Task DeviceRoleNotHeld(string resource, string role, string userName)
    {
        await UserAsync(userName, Permissions.ManageRoleMembers);
        await driver.CreateRoleAsync(role, []);
        await driver.CreateResourceAsync(resource, accessRoles: [role]);
    }

    [When(@"^""(\w+)"" adds themselves to ""(\w+)""$")]
    public async Task AddsSelfToRole(string actor, string role) =>
        await RolesAsync(s => s.AddMemberAsync(driver.Principal(actor), driver.RoleId(role), driver.User(actor).Id));

    private async Task CompletionEventAsync(string name, string role, int day)
    {
        // The administrator saves the event and is responsible, so they hold the completion role.
        var roleId = await driver.CreateRoleAsync(role, [], SlotterDriver.AdminName);
        await driver.CreateResourceAsync("Laser cutter");
        var input = new EventInput(name, null, driver.Day(day, 13), driver.Day(day, 14), null, null, await driver.AdminIdAsync(), [],
            new EventRegistrationInput(true, CompletionRoleIds: [roleId]));
        _event = await driver.CreateEventAsync(input);
    }

    private int? _event;

    [Given(@"^""([^""]+)"" next Monday has completion role ""(\w+)""$")]
    public Task UpcomingCompletion(string name, string role) => CompletionEventAsync(name, role, 7);

    [Given(@"^an event that ended yesterday had completion role ""(\w+)"" and no other use of ""\w+"" exists$")]
    public Task EndedCompletion(string role) => CompletionEventAsync("Laser cutter introduction", role, -1);

    [Then(@"^the role no longer exists and the event no longer has ""\w+"" as completion role$")]
    public async Task RoleGoneEventWithout()
    {
        Assert.True(_results.Single().Succeeded, string.Join(", ", _results.Single().Errors));
        var ev = await driver.WithAsync<EventService, EventSummary?>(async s => await s.GetAsync(await driver.AdministratorAsync(), _event!.Value));
        Assert.Empty(ev!.CompletionRoleIds);
    }

    // --- Return URL (browser) ---

    private string? _returnUrl;

    [Given(@"^the return URL `http://slotter\.example\.org/calendar` on an instance reached as `https://slotter\.example\.org/`$")]
    public void SchemeDiffers()
    {
        // The test instance is reached over http; the same host with the other scheme stands for the proxy case.
        var server = new Uri(driver.Server.BaseUrl);
        _returnUrl = new UriBuilder(server) { Scheme = "https", Path = "/calendar" }.Uri.ToString();
    }

    [Given(@"^the return URL `https://other\.example\.org/` or `https://slotter\.example\.org///other\.example\.org/`$")]
    public void OutsideReturnUrls()
    {
        var server = new Uri(driver.Server.BaseUrl);
        _returnUrls = ["https://other.example.org/", $"{server.Scheme}://{server.Authority}///other.example.org/"];
    }

    private string[] _returnUrls = [];

    [Given(@"^the return URL `(/[^`]*)`$")]
    public void ReturnUrl(string returnUrl) => _returnUrls = [returnUrl];

    private async Task SignInWithAsync(string returnUrl, string userName = "visitor")
    {
        await driver.EnsureUserAsync(userName);
        var page = await driver.PageAsync();
        await page.Context.ClearCookiesAsync();
        await driver.GotoAsync($"/account/login?ReturnUrl={Uri.EscapeDataString(returnUrl)}");
        await driver.SubmitLoginAsync(userName);
        await Expect(page).Not.ToHaveURLAsync(new Regex("/account/login"));
    }

    private readonly List<string> _landed = [];

    [When(@"^the user signs in$")]
    public async Task UserSignsIn()
    {
        foreach (var url in _returnUrl is null ? _returnUrls : [_returnUrl])
        {
            await SignInWithAsync(url);
            _landed.Add(new Uri((await driver.PageAsync()).Url).AbsolutePath);
        }
    }

    [When(@"^""(\w+)"" signs in$")]
    public async Task NamedUserSignsIn(string userName)
    {
        foreach (var url in _returnUrls)
        {
            await SignInWithAsync(url, userName);
            _landed.Add(new Uri((await driver.PageAsync()).Url).AbsolutePath);
        }
    }

    [Then(@"^the home page is shown$")]
    public async Task HomeShown()
    {
        Assert.Equal(_returnUrls.Length, _landed.Count);
        Assert.All(_landed, path => Assert.Equal("/", path));
        await Expect(await driver.PageAsync()).ToHaveURLAsync(new Regex($"^{Regex.Escape(driver.Server.BaseUrl.TrimEnd('/'))}/?$"));
    }
}
