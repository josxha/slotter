using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Steps;

/// <summary>
/// Role pages. "The user" without a step that names one holds every permission. Roles a step mentions without arranging them
/// ("Student assistant") are created with "Manage opening hours" and, where the scenario needs one, the member "jdoe".
/// </summary>
[Binding]
public sealed class RoleSteps(SlotterDriver driver)
{
    private const string Administrator = "Administrator";
    private string? _role;

    [Given(@"^roles `Administrator` \(1 member\) and ""([^""]+)"" \((\d+) members, ""([^""]+)""\)$")]
    public Task Roles(string name, int members, string permission) =>
        driver.CreateRoleAsync(name, [SlotterDriver.Permission(permission)], Members(members));

    [Given(@"^user ""(\w+)"" with name ""(\S+) (\S+)""$")]
    public async Task UserWithName(string userName, string firstName, string lastName)
    {
        await driver.CreateUserAsync(userName, []);
        await driver.SetNameAsync(userName, firstName, lastName);
        driver.Actor = null;
    }

    /// <summary>`Administrator` is a role, not a permission: a user outside it.</summary>
    [Given(@"^a user who holds (""[^""]+"") but not `Administrator`$")]
    public Task UserNotAdministrator(string permissions) =>
        driver.CreateUserAsync(AccountSteps.DefaultUser, Patterns.Quoted(permissions).Select(SlotterDriver.Permission).ToList());

    /// <summary>The administrator who arranges the data is the only member, and the one acting.</summary>
    [Given(@"^`Administrator` has one member$")]
    public Task AdministratorHasOneMember() => driver.ActAsAdministratorAsync();

    [Given(@"^""([^""]+)"" is restricted to role ""([^""]+)""$")]
    public async Task RestrictedToRole(string resource, string role)
    {
        await driver.RoleAsync(role);
        await driver.CreateResourceAsync(resource, accessRoles: [role]);
    }

    [Given(@"^a role ""([^""]+)"" with ""([^""]+)"" and ""([^""]+)"" and three members$")]
    public Task RoleWithMembers(string name, string first, string second)
    {
        _role = name;
        driver.Subject = name;
        return driver.CreateRoleAsync(name, [SlotterDriver.Permission(first), SlotterDriver.Permission(second)], Members(3));
    }

    [Given(@"^a role ""([^""]+)"" with ""([^""]+)"" and ""([^""]+)"", and a user with ""([^""]+)"" and ""([^""]+)"" but not ""([^""]+)""$")]
    public async Task RoleAndRestrictedUser(string name, string first, string second, string held1, string held2, string notHeld)
    {
        await driver.CreateRoleAsync(name, [SlotterDriver.Permission(first), SlotterDriver.Permission(second)]);
        await driver.CreateUserAsync(AccountSteps.DefaultUser, [SlotterDriver.Permission(held1), SlotterDriver.Permission(held2)]);
    }

    [Given(@"^the role ""([^""]+)"" has (\d+) members$")]
    public async Task RoleHasMembers(string role, int count)
    {
        await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours], Members(count));
        driver.Actor = null;
    }

    [Given(@"^the role ""([^""]+)"" has (\d+) members, among them ""(\w+)""$")]
    public Task RoleHasMembersAmongThem(string role, int count, string member) => RoleHasMembersAmongThem(role, count, member, null, null);

    [Given(@"^the role ""([^""]+)"" has (\d+) members, among them ""(\w+)"" with name ""(\S+) (\S+)""$")]
    public async Task RoleHasMembersAmongThem(string role, int count, string member, string? firstName, string? lastName)
    {
        await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours], [.. Members(count - 1), member]);
        if (firstName is not null)
        {
            await driver.SetNameAsync(member, firstName, lastName!);
        }

        driver.Actor = null;
    }

    [When(@"^the user opens the role ""([^""]+)""$")]
    public Task OpensRole(string role) => OpenRoleAsync(role);

    [When(@"^the user searches ""([^""]+)"" in the members of ""([^""]+)""$")]
    public Task SearchMembers(string text, string role) => SearchMembersAsync(role, text);

    [When(@"^the user searches ""(\w+)"" in the members of ""([^""]+)"", removes ""\1"" and confirms the dialog$")]
    public async Task SearchAndRemove(string member, string role)
    {
        var page = await SearchMembersAsync(role, member);
        await Confirm(page, MemberRow(page, member), "Role_Members_Remove", confirm: true);
        await Expect(page.GetByText(driver.Text("Role_Members_Removed", member, role))).ToBeVisibleAsync();
    }

    [Then(@"^(\d+) members are listed and further pages are offered$")]
    public async Task MembersPaged(int count)
    {
        var page = await driver.PageAsync();
        var grid = page.GetByTestId("role-members");
        await Expect(MemberRows(grid)).ToHaveCountAsync(count);
        await Expect(grid.GetByRole(AriaRole.Button, new() { Name = "Next page" })).ToBeEnabledAsync();
    }

    [Then(@"^only ""(\w+)"" is listed$")]
    public async Task OnlyMemberListed(string member)
    {
        var grid = (await driver.PageAsync()).GetByTestId("role-members");
        await Expect(MemberRows(grid)).ToHaveCountAsync(1);
        await Expect(MemberRows(grid).First).ToContainTextAsync(member);
    }

    /// <summary>A user no step arranged holds "manage roles" and the permission to grant.</summary>
    [When(@"^the user creates ""([^""]+)"", checks ""([^""]+)"" and saves$")]
    public async Task CreateRole(string name, string permission)
    {
        _role = name;
        await driver.EnsureUserAsync(AccountSteps.DefaultUser, Permissions.ManageRoles, SlotterDriver.Permission(permission));
        await driver.SignInAsync(driver.Actor!);
        var page = await driver.GotoAsync("/roles/new");
        await SlotterDriver.FillAsync(page.GetByLabel("Name"), name);
        await page.GetByRole(AriaRole.Checkbox, new() { NameRegex = Patterns.IgnoreCase(permission) }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
    }

    [When(@"^the user opens the role form$")]
    public async Task OpenRoleForm()
    {
        await driver.ActAsync();
        await driver.GotoAsync("/roles/new");
    }

    [When(@"^the user saves a role with the name of an existing role$")]
    public async Task SaveDuplicate()
    {
        _role = "Student assistant";
        await driver.CreateRoleAsync(_role, []);
        await OpenRoleForm();
        var page = await driver.PageAsync();
        await SlotterDriver.FillAsync(NameField(page), _role);
        await page.GetByRole(AriaRole.Checkbox, new() { NameRegex = Patterns.IgnoreCase("Manage opening hours") }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
    }

    [When(@"^the user searches ""([^""]+)"" in the role ""([^""]+)"" and selects the result$")]
    public async Task SearchAndSelect(string text, string role)
    {
        var page = await OpenRoleAsync(role);
        await page.GetByLabel(driver.Text("Role_Members_Add")).FillAsync(text);
        await page.GetByRole(AriaRole.Option).First.ClickAsync();
    }

    /// <summary>"jdoe" holds the role, "jdoe2" matches the search too but does not hold it.</summary>
    [When(@"^the user searches for a user who already holds the role$")]
    public async Task SearchMember()
    {
        var page = await OpenRoleAsync("Student assistant", "jdoe");
        var actor = driver.Actor;
        await driver.CreateUserAsync("jdoe2", []);
        driver.Actor = actor;
        await page.GetByLabel(driver.Text("Role_Members_Add")).FillAsync("jdoe");
    }

    [When(@"^the user removes ""(\w+)"" from ""([^""]+)"" and confirms the dialog$")]
    public Task RemoveAndConfirm(string member, string role) => RemoveAsync(role, member, confirm: true);

    [When(@"^the user removes ""(\w+)"" and cancels the dialog$")]
    public Task RemoveAndCancel(string member) => RemoveAsync("Student assistant", member, confirm: false);

    [When(@"^the user tries to remove that member$")]
    public async Task RemoveLastAdministrator()
    {
        _role = Administrator;
        await driver.ActAsync();
        var page = await driver.GotoAsync("/roles");
        await page.GetByRole(AriaRole.Link, new() { Name = Administrator, Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/roles/.+"));
        await Confirm(page, MemberRow(page, SlotterDriver.AdminName), "Role_Members_Remove", confirm: true);
    }

    [When(@"^the user opens `Administrator`$")]
    public async Task OpenAdministrator()
    {
        _role = Administrator;
        await driver.ActAsync();
        var page = await driver.GotoAsync("/roles");
        await page.GetByRole(AriaRole.Link, new() { Name = Administrator, Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/roles/.+"));
    }

    [Scope(Feature = "role-management-ui")]
    [When(@"^the user deletes ""([^""]+)"" \((\d+) members\) and confirms the dialog stating \d+ members$")]
    public async Task DeleteWithMembers(string role, int members)
    {
        _role = role;
        await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours], Members(members));
        var page = await OpenListAsync();
        await Confirm(page, ListRow(page, role), "Role_Delete", confirm: true,
            dialogText: driver.Text("Role_Delete_Confirm", role, members));
    }

    [Scope(Feature = "role-management-ui")]
    [When(@"^the user deletes ""([^""]+)"" and cancels$")]
    public async Task DeleteAndCancel(string role)
    {
        _role = role;
        await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours]);
        var page = await OpenListAsync();
        await Confirm(page, ListRow(page, role), "Role_Delete", confirm: false);
    }

    /// <summary>The role was arranged by a step.</summary>
    [Scope(Feature = "role-management-ui")]
    [When(@"^the user deletes ""([^""]+)"" and confirms$")]
    public async Task DeleteArranged(string role)
    {
        _role = role;
        var page = await OpenListAsync();
        await Confirm(page, ListRow(page, role), "Role_Delete", confirm: true);
    }

    [When(@"^the user chooses ""copy"" on ""([^""]+)""$")]
    public Task CopyOn(string role) => CopyAsync(role);

    // --- Built-in role `Signed-in users` ---

    private const string SignedInUsers = "Signed-in users";

    [When(@"^the user opens `Signed-in users`, checks ""([^""]+)"" and saves$")]
    public async Task GrantToSignedInUsers(string permission)
    {
        _role = SignedInUsers;
        var page = await OpenSignedInUsersAsync();
        await page.GetByRole(AriaRole.Checkbox, new() { NameRegex = Patterns.IgnoreCase(permission) }).CheckAsync();
        await page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
    }

    [When(@"^the user opens `Signed-in users`$")]
    public async Task OpenSignedInUsers()
    {
        _role = SignedInUsers;
        await OpenSignedInUsersAsync();
    }

    private async Task<IPage> OpenSignedInUsersAsync()
    {
        var page = await OpenListAsync();
        await page.GetByRole(AriaRole.Link, new() { Name = SignedInUsers, Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/roles/.+"));
        return page;
    }

    [Then(@"^the role is saved, a success message is shown and the name cannot be changed$")]
    public async Task SignedInUsersSaved()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Form_Saved", SignedInUsers))).ToBeVisibleAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/roles$"));
        await page.GetByRole(AriaRole.Link, new() { Name = SignedInUsers, Exact = true }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex("/roles/.+"));
        await Expect(NameField(page)).Not.ToBeEditableAsync();
    }

    [Then(@"^`Signed-in users` is listed second with ""all signed-in users"" and ""([^""]+)""$")]
    public async Task SignedInUsersSecond(string permission)
    {
        var rows = (await driver.PageAsync()).GetByRole(AriaRole.Row);
        await Expect(rows.Nth(2)).ToContainTextAsync(new Regex(
            $"{SignedInUsers}.*{Regex.Escape(driver.Text("Role_AllSignedInUsers"))}.*{Regex.Escape(permission)}", RegexOptions.Singleline | RegexOptions.IgnoreCase));
    }

    [Then(@"^a hint states that every signed-in user holds the role and no member list, search or remove action is shown$")]
    public async Task ImplicitMembersHint()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Members_Implicit"))).ToBeVisibleAsync();
        await Expect(page.GetByTestId("role-members")).ToHaveCountAsync(0);
        await Expect(page.GetByTestId("role-member-search")).ToHaveCountAsync(0);
        await Expect(page.GetByLabel(driver.Text("Role_Members_Add"))).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Role_Members_Remove") })).ToHaveCountAsync(0);
    }

    [Then(@"^`Administrator` and `Signed-in users` offer no delete action$")]
    public async Task NoDeleteForBuiltIn()
    {
        var page = await driver.PageAsync();
        foreach (var role in new[] { Administrator, SignedInUsers })
        {
            await Expect(ListRow(page, role)).ToBeVisibleAsync();
            await Expect(ListRow(page, role).GetByRole(AriaRole.Button, new() { Name = driver.Text("Role_Delete") })).ToHaveCountAsync(0);
        }
    }

    [Then(@"^the role is saved and a success message is shown$")]
    public async Task RoleSaved()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Form_Saved", _role!))).ToBeVisibleAsync();
        await driver.GotoAsync("/roles");
        await Expect(page.GetByRole(AriaRole.Cell, new() { Name = _role, Exact = true })).ToBeVisibleAsync();
    }

    [Then(@"^`Administrator` is listed first with 1 member and ""all permissions"", then ""([^""]+)"" with (\d+) members and ""([^""]+)""$")]
    public async Task ListOrder(string role, int members, string permission)
    {
        // Rows of roles that hold the permissions of the acting users may lie in between.
        var page = await driver.PageAsync();
        var rows = page.GetByRole(AriaRole.Row);
        await Expect(rows.Nth(1)).ToContainTextAsync(new Regex($"{Administrator}.*\\b1\\b.*{driver.Text("Role_AllPermissions")}", RegexOptions.Singleline));
        await Expect(ListRow(page, role)).ToContainTextAsync(new Regex($"\\b{members}\\b.*{Regex.Escape(permission)}\\s*$", RegexOptions.Singleline));
    }

    [Then(@"^""([^""]+)"" is listed under ""([^""]+)"" and ""([^""]+)"" under ""([^""]+)""$")]
    public async Task ListedUnder(string first, string firstCategory, string second, string secondCategory)
    {
        var page = await driver.PageAsync();
        await Expect(CategoryOf(page, first)).ToHaveTextAsync(firstCategory);
        await Expect(CategoryOf(page, second)).ToHaveTextAsync(secondCategory);
    }

    /// <summary>The category heading above the permission's checkbox: the form lists each category's heading, then its permissions.</summary>
    private static ILocator CategoryOf(IPage page, string permission) =>
        page.GetByRole(AriaRole.Checkbox, new() { NameRegex = Patterns.IgnoreCase(permission) })
            .Locator("xpath=ancestor::div[preceding-sibling::*[contains(@class,'mud-typography-subtitle1')]][1]" +
                     "/preceding-sibling::*[contains(@class,'mud-typography-subtitle1')][1]");

    [Then(@"^name and permissions cannot be changed and all permissions are selected$")]
    public async Task AdministratorReadOnly()
    {
        var page = await driver.PageAsync();
        await Expect(NameField(page)).Not.ToBeEditableAsync();
        var boxes = page.GetByRole(AriaRole.Checkbox);
        await Expect(boxes).ToHaveCountAsync(Permissions.All.Count);
        foreach (var box in await boxes.AllAsync())
        {
            await Expect(box).ToBeCheckedAsync();
            await Expect(box).ToBeDisabledAsync();
        }
    }

    [Then(@"^an error is shown at the name field and the entered values remain$")]
    public async Task NameError()
    {
        var page = await driver.PageAsync();
        await Expect(SlotterDriver.FieldError(page, NameField(page))).ToHaveTextAsync(driver.Text("Role_Err_NameInUse"));
        await Expect(NameField(page)).ToHaveValueAsync(_role!);
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { NameRegex = Patterns.IgnoreCase("Manage opening hours") })).ToBeCheckedAsync();
    }

    [Then(@"^""(\w+)"" is a member of ""([^""]+)"" and a success message is shown$")]
    public async Task IsMember(string member, string role)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Members_Added", member, role))).ToBeVisibleAsync();
        await Expect(MemberRow(page, member)).ToBeVisibleAsync();
    }

    [Then(@"^that user is not offered as a result$")]
    public async Task NotOffered()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex("jdoe2") })).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Option, new() { NameRegex = new Regex(@"jdoe(?!2)") })).ToHaveCountAsync(0);
    }

    [Then(@"^""(\w+)"" no longer holds the role$")]
    public async Task NoLongerMember(string member)
    {
        await Expect(MemberRow(await driver.PageAsync(), member)).ToHaveCountAsync(0);
        await Expect(MemberRow(await ReloadAsync(), member)).ToHaveCountAsync(0);
    }

    [Then(@"^""(\w+)"" still holds the role$")]
    public async Task StillMember(string member)
    {
        // No message follows a cancel; the live page keeps the row, then the stored role keeps the member.
        await Expect(MemberRow(await driver.PageAsync(), member)).ToBeVisibleAsync();
        await Expect(MemberRow(await ReloadAsync(), member)).ToBeVisibleAsync();
    }

    [Then(@"^the members are listed without add and remove actions and a hint states that only administrators can change them$")]
    public async Task MembersReadOnly()
    {
        var page = await driver.PageAsync();
        await Expect(MemberRow(page, SlotterDriver.AdminName)).ToBeVisibleAsync();
        await Expect(page.GetByLabel(driver.Text("Role_Members_Add"))).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Role_Members_Remove") })).ToHaveCountAsync(0);
        await Expect(page.GetByText(driver.Text("Role_Members_AdministratorsOnly"))).ToBeVisibleAsync();
    }

    [Then(@"^the members are listed without add and remove actions and a hint states that ""Manage role members"" is needed$")]
    public async Task MembersNeedPermission()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Members_NotPermitted"))).ToBeVisibleAsync();
        await Expect(page.GetByTestId("role-members")).ToBeVisibleAsync();
        await Expect(page.GetByLabel(driver.Text("Role_Members_Add"))).ToHaveCountAsync(0);
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = driver.Text("Role_Members_Remove") })).ToHaveCountAsync(0);
    }

    [When(@"^the user opens `/roles` and the role ""([^""]+)""$")]
    public async Task OpensListAndRole(string role)
    {
        if (!TryRoleId(role, out _))
        {
            await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours]);
        }

        await driver.ActAsync();
        var page = await driver.GotoAsync("/roles");
        await Expect(page.GetByRole(AriaRole.Link, new() { Name = role, Exact = true })).ToBeVisibleAsync();
        _listButtons = await page.GetByRole(AriaRole.Button).Or(page.GetByRole(AriaRole.Link)).AllInnerTextsAsync();
        _listLabels = await page.Locator("[aria-label]").EvaluateAllAsync<string[]>("els => els.map(e => e.getAttribute('aria-label'))");
        await OpenRoleAsync(role);
    }

    private IReadOnlyList<string> _listButtons = [];
    private IReadOnlyList<string> _listLabels = [];

    [Then(@"^no ""New role"", copy or delete actions are offered, name and permissions cannot be changed, and members can be added$")]
    public async Task MemberManagerView()
    {
        Assert.DoesNotContain(_listButtons, t => t.Contains(driver.Text("Role_List_New"), StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(driver.Text("Common_Copy"), _listLabels);
        Assert.DoesNotContain(driver.Text("Role_Delete"), _listLabels);
        var page = await driver.PageAsync();
        await Expect(page.GetByLabel("Name")).ToBeDisabledAsync();
        await Expect(page.GetByRole(AriaRole.Checkbox, new() { NameRegex = Patterns.IgnoreCase("Manage opening hours") })).ToBeDisabledAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true })).ToHaveCountAsync(0);
        await Expect(page.GetByLabel(driver.Text("Role_Members_Add"))).ToBeEnabledAsync();
    }

    [Then(@"^the rejection message is shown and the member remains$")]
    public async Task LastAdministratorRejected()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Err_LastAdministrator"))).ToBeVisibleAsync();
        await Expect(MemberRow(await ReloadAsync(), SlotterDriver.AdminName)).ToBeVisibleAsync();
    }

    [Then(@"^the role disappears from the list and a success message is shown$")]
    public async Task RoleDeleted()
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Deleted", _role!))).ToBeVisibleAsync();
        await Expect(ListRow(page, _role!)).ToHaveCountAsync(0);
    }

    [Then(@"^the role still exists$")]
    public async Task RoleExists() => await Expect(ListRow(await ReloadAsync(), _role!)).ToBeVisibleAsync();

    [Then(@"^an error names ""([^""]+)"" and ""([^""]+)"" still exists$")]
    public async Task RoleInUse(string resource, string role)
    {
        var page = await driver.PageAsync();
        await Expect(page.GetByText(driver.Text("Role_Err_RoleUsedByResource", resource), new() { Exact = true })).ToBeVisibleAsync();
        await Expect(ListRow(await ReloadAsync(), role)).ToBeVisibleAsync();
    }

    [Then(@"^""([^""]+)"" exists with the same permissions and no members$")]
    public async Task CopyExists(string name)
    {
        var page = await driver.GotoAsync("/roles");
        await Expect(ListRow(page, name)).ToContainTextAsync(new Regex(@"\b0\b.*Book resources, View bookings", RegexOptions.Singleline));
    }

    [Then(@"^the form has only ""([^""]+)"" selected and shows that some permissions were not copied$")]
    public async Task OnlySelected(string permission)
    {
        var page = await driver.PageAsync();
        var checkedBoxes = page.GetByRole(AriaRole.Checkbox, new() { Checked = true });
        await Expect(checkedBoxes).ToHaveCountAsync(1);
        await Expect(checkedBoxes).ToHaveAccessibleNameAsync(new Regex(Regex.Escape(permission), RegexOptions.IgnoreCase));
        await Expect(page.GetByText(driver.Text("Role_Form_CopyLeftOutHint"))).ToBeVisibleAsync();
    }

    private static string[] Members(int count) => Enumerable.Range(1, count).Select(i => $"member{i}").ToArray();

    private ILocator NameField(IPage page) => page.GetByLabel(driver.Text("Role_Form_Name"));

    private static ILocator ListRow(IPage page, string role) =>
        page.GetByRole(AriaRole.Row).Filter(new() { Has = page.GetByRole(AriaRole.Link, new() { Name = role, Exact = true }) });

    private static ILocator MemberRow(IPage page, string member) =>
        page.GetByRole(AriaRole.Row).Filter(new() { Has = page.GetByRole(AriaRole.Cell, new() { Name = member, Exact = true }) });

    private async Task<IPage> OpenListAsync()
    {
        await driver.ActAsync();
        return await driver.GotoAsync("/roles");
    }

    /// <summary>Opens the edit page of <paramref name="role"/>, created with "Manage opening hours" and <paramref name="members"/> if no step did.</summary>
    private async Task<IPage> OpenRoleAsync(string role, params string[] members)
    {
        _role = role;
        if (!TryRoleId(role, out var id))
        {
            id = await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours], members);
        }

        await driver.ActAsync();
        return await driver.GotoAsync($"/roles/{id}");
    }

    private bool TryRoleId(string role, out string id)
    {
        try
        {
            id = driver.RoleId(role);
            return true;
        }
        catch (InvalidOperationException)
        {
            id = "";
            return false;
        }
    }

    private async Task RemoveAsync(string role, string member, bool confirm)
    {
        var page = await OpenRoleAsync(role, member);
        await Confirm(page, MemberRow(page, member), "Role_Members_Remove", confirm);
        if (confirm)
        {
            // Wait for the app to finish before the Then step reloads.
            await Expect(page.GetByText(driver.Text("Role_Members_Removed", member, role))).ToBeVisibleAsync();
        }
    }

    private async Task<IPage> CopyAsync(string role)
    {
        await driver.ActAsync();
        var page = await driver.GotoAsync($"/roles/new?copy={driver.RoleId(role)}");
        return page;
    }

    /// <summary>Clicks the row's action <paramref name="action"/> and answers the confirmation dialog.</summary>
    private async Task Confirm(IPage page, ILocator row, string action, bool confirm, string? dialogText = null)
    {
        await row.GetByRole(AriaRole.Button, new() { Name = driver.Text(action) }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        if (dialogText is not null)
        {
            await Expect(dialog).ToContainTextAsync(dialogText);
        }

        await dialog.GetByRole(AriaRole.Button, new() { Name = driver.Text(confirm ? action : "Role_Cancel"), Exact = true }).ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
    }

    private async Task<IPage> SearchMembersAsync(string role, string text)
    {
        var page = await OpenRoleAsync(role);
        var grid = page.GetByTestId("role-members");
        // The grid loads its first page after the circuit starts; a search typed before that is overwritten.
        await Expect(MemberRows(grid)).Not.ToHaveCountAsync(0);
        var caption = grid.Locator(".mud-table-pagination-caption").Last;
        var before = await caption.InnerTextAsync();
        await page.GetByLabel(driver.Text("Role_Members_Search")).FillAsync(text);
        // The pager caption ("1-25 of 60") changes once the filtered page is loaded.
        await Expect(caption).Not.ToHaveTextAsync(before);
        return page;
    }

    /// <summary>Data rows of the member grid (the pager and empty-state rows have no cell with a user name).</summary>
    private static ILocator MemberRows(ILocator grid) => grid.Locator("tbody tr.mud-table-row");

    private async Task<IPage> ReloadAsync()
    {
        var page = await driver.PageAsync();
        return await driver.GotoAsync(new Uri(page.Url).PathAndQuery);
    }
}
