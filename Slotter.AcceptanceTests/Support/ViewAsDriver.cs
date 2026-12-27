using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Slotter.Authorization;
using Slotter.ViewAs;
using static Microsoft.Playwright.Assertions;

namespace Slotter.AcceptanceTests.Support;

/// <summary>
/// Starts views (view-as) for the steps of view-as, view-as-ui and user-management. A view lives in the sign-in cookie, so it is
/// started in the browser: through the page (UI capabilities) or by posting the start form over the browser's connection.
/// </summary>
public static class ViewAsDriver
{
    /// <summary>
    /// Posts the start form as <paramref name="userName"/> with the browser's cookies and antiforgery token; returns where the endpoint
    /// redirects: <c>/</c> after a started view, <c>/view-as?error=…</c> after a rejected one.
    /// </summary>
    public static async Task<string> PostStartAsync(this SlotterDriver driver, string userName, string kind, IEnumerable<string>? roleIds = null,
        string? viewedUserId = null)
    {
        await driver.SignInAsync(userName);
        var page = await driver.PageAsync();
        // The prerendered home page holds the sign-out form of the static user menu, with a token for the signed-in user.
        var home = await (await page.Context.APIRequest.GetAsync("/")).TextAsync();
        var token = Regex.Match(home, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value;
        Assert.NotEmpty(token);
        var form = page.Context.APIRequest.CreateFormData();
        form.Set("__RequestVerificationToken", token);
        form.Set("kind", kind);
        foreach (var id in roleIds ?? [])
        {
            form.Append("roleIds", id);
        }

        if (viewedUserId is not null)
        {
            form.Set("userId", viewedUserId);
        }

        var response = await page.Context.APIRequest.PostAsync("/account/view-as/start", new() { Form = form, MaxRedirects = 0 });
        Assert.Equal(302, response.Status);
        return response.Headers["location"];
    }

    /// <summary>Starts a view as roles over HTTP and checks that it started.</summary>
    public static async Task ViewAsRolesAsync(this SlotterDriver driver, string userName, params string[] roles)
    {
        var ids = new List<string>();
        foreach (var role in roles)
        {
            ids.Add(await driver.RoleAsync(role));
        }

        Assert.Equal("/", await driver.PostStartAsync(userName, ViewEndpoints.KindRoles, ids));
    }

    /// <summary>Starts a view as <paramref name="viewed"/> over HTTP and checks that it started.</summary>
    public static async Task ViewAsUserAsync(this SlotterDriver driver, string userName, string viewed) =>
        Assert.Equal("/", await driver.PostStartAsync(userName, ViewEndpoints.KindUser, viewedUserId: driver.User(viewed).Id));

    /// <summary>The account <paramref name="userName"/>, created without permissions unless a step created it.</summary>
    public static async Task<string> AccountAsync(this SlotterDriver driver, string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [], act: false);
        }

        return driver.User(userName).Id;
    }

    /// <summary>Makes <paramref name="userName"/> a member of <c>Administrator</c>.</summary>
    public static async Task MakeAdministratorAsync(this SlotterDriver driver, string userName)
    {
        var id = await driver.AccountAsync(userName);
        var admin = await driver.AdministratorAsync();
        var result = await driver.WithAsync<RoleService, RoleResult>(s => s.AddMemberAsync(admin, BuiltInRoles.AdministratorId, id));
        Assert.True(result.Succeeded, string.Join(", ", result.Errors));
    }

    /// <summary>Opens "View as" from the user menu of the home page; returns the dialog.</summary>
    public static async Task<ILocator> OpenViewAsDialogAsync(this SlotterDriver driver)
    {
        var page = await driver.GotoAsync("/");
        await page.Locator($".mud-appbar button[title='{driver.Text("UserMenu_Open")}']").ClickAsync();
        await page.Locator(".mud-popover-open").GetByText(driver.Text("UserMenu_ViewAs"), new() { Exact = true }).ClickAsync();
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Expect(dialog.GetByTestId("view-as-roles").Or(dialog.GetByTestId("view-as-user")).First).ToBeVisibleAsync();
        return dialog;
    }

    /// <summary>Starts a view through "View as" in the user menu: checks <paramref name="roles"/> and confirms.</summary>
    public static async Task StartRolesViewOnPageAsync(this SlotterDriver driver, params string[] roles)
    {
        var page = await driver.PageAsync();
        var form = (await driver.OpenViewAsDialogAsync()).GetByTestId("view-as-roles");
        foreach (var role in roles)
        {
            await form.GetByText(role, new() { Exact = true }).ClickAsync();
        }

        await form.GetByRole(AriaRole.Button, new() { Name = driver.Text("ViewAs_StartRoles") }).ClickAsync();
        await Expect(page.GetByTestId("view-banner")).ToBeVisibleAsync();
    }

    /// <summary>Starts a view as <paramref name="viewed"/> through "View as this user" in the user form.</summary>
    public static async Task StartUserViewInFormAsync(this SlotterDriver driver, string viewed)
    {
        var page = await driver.GotoAsync($"/users/{driver.User(viewed).Id}");
        await page.GetByRole(AriaRole.Button, new() { Name = driver.Text("ViewAs_ThisUser") }).ClickAsync();
        await Expect(page.GetByTestId("view-banner")).ToBeVisibleAsync();
    }

    /// <summary>Checks that the home page shows the banner of a view as <paramref name="name"/>.</summary>
    public static async Task ExpectHomeInViewAsync(this SlotterDriver driver, string name)
    {
        var page = await driver.PageAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"^https?://[^/]+/$"));
        await Expect(page.GetByTestId("view-banner-name")).ToHaveTextAsync(driver.Text("ViewAs_Banner", name));
    }
}
