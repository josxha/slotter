using Bunit;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Authorization;
using Slotter.Configuration;
using Slotter.Users;
using Slotter.Components.Pages.Users;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>The user form: create, edit, password, deactivation and deletion (user-management).</summary>
public sealed class UserEditPageTests : PageTestContext
{
    private ApplicationUser _admin = default!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _admin = await SignInAsync("admin", [.. Permissions.All]);
    }

    private Task<ApplicationUser?> FindAsync(string userName) =>
        WithAsync<UserManager<ApplicationUser>, ApplicationUser?>(users => users.FindByNameAsync(userName));

    private IRenderedComponent<UserEdit> Render(string? id = null)
    {
        var page = RenderPage<UserEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    private async Task<IRenderedComponent<UserEdit>> EditAsync(string userName, Action<ApplicationUser>? change = null)
    {
        var user = await App.CreateUserAsync(userName);
        if (change is not null)
        {
            await WithAsync<UserManager<ApplicationUser>, IdentityResult>(async users =>
            {
                var stored = (await users.FindByIdAsync(user.Id))!;
                change(stored);
                return await users.UpdateAsync(stored);
            });
        }

        return Render(user.Id);
    }

    private async Task NewAsync(IRenderedComponent<UserEdit> page, string userName)
    {
        await FillAsync(page, "User name", userName);
        await FillAsync(page, "Email", $"{userName}@example.org");
        await FillAsync(page, "First name", "Ben");
        await FillAsync(page, "Last name", "Example");
    }

    [Fact]
    public async Task New_user_gets_an_invitation()
    {
        var page = Render();
        await NewAsync(page, "ben");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/users", Navigation.Uri));
        Assert.Contains("User ben created.", StatusMessages());
        var ben = (await FindAsync("ben"))!;
        Assert.Equal("Ben", ben.FirstName);
        Assert.Null(ben.PasswordHash);
    }

    [Fact]
    public async Task New_user_with_password_needs_one()
    {
        var page = Render();
        await NewAsync(page, "ben");
        await ChooseAsync(page, "Set password");

        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Enter a password.", page.Markup));
        Assert.Null(await FindAsync("ben"));

        await FillAsync(page, "Password", "Other-456");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/users", Navigation.Uri));
        Assert.True(await WithAsync<UserManager<ApplicationUser>, bool>(async users => await users.CheckPasswordAsync((await users.FindByNameAsync("ben"))!, "Other-456")));
    }

    [Fact]
    public async Task Used_user_name_is_marked()
    {
        var page = Render();
        await NewAsync(page, "admin");
        await FillAsync(page, "Email", "free@example.org");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("This user name is already taken.", page.Markup));
        Assert.DoesNotContain("/users", Navigation.Uri);
    }

    [Fact]
    public async Task Edit_saves_name_and_roles()
    {
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(roles => roles.CreateAsync(new IdentityRole("Staff")));
        var page = await EditAsync("ben");
        await FillAsync(page, "First name", "Benjamin");
        Assert.DoesNotContain(page.FindAll("label.mud-checkbox"), l => l.TextContent.Contains("Signed-in users"));
        var staff = page.FindAll("label.mud-checkbox").Single(l => l.TextContent.Contains("Staff")).QuerySelector("input")!;
        await page.InvokeAsync(() => staff.ChangeAsync(new() { Value = true }));

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/users", Navigation.Uri));
        Assert.Contains("User ben saved.", StatusMessages());
        var ben = (await FindAsync("ben"))!;
        Assert.Equal("Benjamin", ben.FirstName);
        Assert.True(await WithAsync<UserManager<ApplicationUser>, bool>(users => users.IsInRoleAsync(ben, "Staff")));
    }

    [Fact]
    public void Unknown_user_shows_not_found()
    {
        var page = RenderPage<UserEdit>(p => p.Add(x => x.Id, "missing"));

        page.WaitForAssertion(() => Assert.Contains("The user does not exist.", page.Markup));
    }

    [Fact]
    public async Task Set_password_email_is_sent()
    {
        var page = await EditAsync("ben");

        await ClickAsync(page, "Send set-password email");

        page.WaitForAssertion(() => Assert.Contains(StatusMessages(), s => s.Contains("ben@example.org")));
    }

    [Fact]
    public async Task Administrator_sets_a_password_or_cancels()
    {
        var page = await EditAsync("ben");

        var cancelled = ClickAsync(page, "Set password");
        await AnswerDialogAsync("Cancel");
        await cancelled;

        var set = ClickAsync(page, "Set password");
        Dialogs!.WaitForElement("input");
        await FillAsync(Dialogs!, "Password", "Other-456");
        await AnswerDialogAsync("Set password");
        await set;

        Assert.Contains("New password set for ben.", StatusMessages());
        Assert.True(await WithAsync<UserManager<ApplicationUser>, bool>(async users => await users.CheckPasswordAsync((await users.FindByNameAsync("ben"))!, "Other-456")));
    }

    [Fact]
    public async Task Deactivate_after_confirmation_and_reactivate()
    {
        var page = await EditAsync("ben");

        var deactivate = ClickAsync(page, "Deactivate");
        await AnswerDialogAsync("Deactivate");
        await deactivate;
        page.WaitForAssertion(() => Assert.Contains(page.FindAll("button"), b => b.TextContent.Trim() == "Reactivate"));
        Assert.True((await FindAsync("ben"))!.IsDeactivated);

        await ClickAsync(page, "Reactivate");

        Assert.Contains("ben reactivated.", StatusMessages());
        Assert.False((await FindAsync("ben"))!.IsDeactivated);
    }

    [Fact]
    public async Task Delete_after_confirmation()
    {
        var page = await EditAsync("ben");

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.EndsWith("/users", Navigation.Uri));
        Assert.Contains("ben deleted.", StatusMessages());
        Assert.Null(await FindAsync("ben"));
    }

    [Fact]
    public async Task Directory_account_keeps_its_identifiers()
    {
        var page = await EditAsync("ben", u => u.LoginMethod = LoginMethod.Ldap);

        Assert.True(Field(page, "User name").HasAttribute("disabled"));
        Assert.True(Field(page, "First name").HasAttribute("disabled"));
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() == "Set password");
    }

    [Fact]
    public void Own_account_cannot_be_deactivated_or_deleted()
    {
        var page = Render(_admin.Id);

        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() is "Deactivate" or "Delete");
    }

    [Fact]
    public async Task Account_with_more_permissions_cannot_be_managed()
    {
        await SignInAsync("helpdesk", Permissions.ManageUsers);
        var page = Render(_admin.Id);

        Assert.Contains("This account has permissions you do not hold.", page.Markup);
        Assert.True(Field(page, "Email").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Without_local_sign_in_offers_neither_new_users_nor_password_actions()
    {
        Context.Services.AddSingleton(new Slotter.Authentication.SignInModes(Options.Create(new AccountOptions { AllowLocalSignIn = false }),
            Options.Create(new Slotter.Authentication.OidcOptions()), App.Services.GetRequiredService<Slotter.Authentication.LdapAuthenticator>()));
        UseOnRendererSide<UserAdminService>();

        var create = RenderPage<UserEdit>(p => p.Add(x => x.Id, null));
        create.WaitForAssertion(() => Assert.Contains("Local sign-in is turned off", create.Markup));
        Assert.Empty(create.FindAll("input"));

        var edit = await EditAsync("ben");
        Assert.DoesNotContain(edit.FindAll("button"), b => b.TextContent.Contains("Set password") || b.TextContent.Contains("set-password email"));
        Assert.Contains(edit.FindAll("button"), b => b.TextContent.Contains("Delete"));
    }
}
