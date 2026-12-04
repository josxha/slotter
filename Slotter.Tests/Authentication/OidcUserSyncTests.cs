using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Authentication;

public sealed class OidcUserSyncTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    private async Task<OidcSyncResult> SyncAsync(params (string Type, string Value)[] claims)
    {
        using var scope = _f.Services.CreateScope();
        var users = (SlotterUserManager)scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var oidc = new OidcOptions { ClaimMapping = { Attributes = { ["student-number"] = "student_id" } } };
        var sync = new OidcUserSync(users, scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), Options.Create(oidc),
            scope.ServiceProvider.GetRequiredService<ILogger<OidcUserSync>>());
        var subject = claims.First(c => c.Type == "sub").Value;
        return await sync.CreateOrUpdateAsync(subject, new ClaimsPrincipal(new ClaimsIdentity(claims.Select(c => new Claim(c.Type, c.Value)), "oidc")));
    }

    private async Task<ApplicationUser?> FindBySubjectAsync(string subject)
    {
        using var scope = _f.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByLoginAsync(OidcOptions.Scheme, subject);
    }

    private static (string, string)[] Anna(string subject = "s-anna", string email = "anna@example.org", string lastName = "Muster") =>
        [("sub", subject), ("preferred_username", "anna"), ("email", email), ("given_name", "Anna"), ("family_name", lastName)];

    [Fact]
    public async Task First_sign_in_creates_linked_account_with_confirmed_email()
    {
        var result = await SyncAsync(Anna());

        Assert.NotNull(result.User);
        var user = await FindBySubjectAsync("s-anna");
        Assert.NotNull(user);
        Assert.Equal(("anna", "anna@example.org", "Anna", "Muster", LoginMethod.Oidc, true),
            (user.UserName, user.Email, user.FirstName, user.LastName, user.LoginMethod, user.EmailConfirmed));
        Assert.True(user.HasExternalProfile);
        var created = Assert.Single(await _f.EventsAsync(), e => e.Type == EventTypes.Authentication.AccountCreated);
        Assert.Equal(nameof(LoginMethod.Oidc), created.Details[EventDetailKeys.Method]);
    }

    [Fact]
    public async Task First_account_becomes_administrator_second_does_not()
    {
        var first = (await SyncAsync(Anna())).User!;
        var second = (await SyncAsync(("sub", "s-ben"), ("preferred_username", "ben"))).User!;

        Assert.True(await _f.IsInRoleAsync(first, Roles.Administrator));
        Assert.False(await _f.IsInRoleAsync(second, Roles.Administrator));
    }

    [Fact]
    public async Task Email_is_used_as_user_name_when_claim_is_missing()
    {
        var result = await SyncAsync(("sub", "s1"), ("email", "anna@example.org"));

        Assert.Equal("anna@example.org", result.User!.UserName);
    }

    [Fact]
    public async Task Without_user_name_and_email_no_account_is_created()
    {
        var result = await SyncAsync(("sub", "s1"), ("given_name", "Anna"));

        Assert.Equal((null, SignInFailureReasons.MissingClaims), (result.User, result.FailureReason));
        Assert.Null(await FindBySubjectAsync("s1"));
    }

    [Fact]
    public async Task Returning_user_gets_profile_updated()
    {
        await SyncAsync(Anna());

        await SyncAsync(Anna(email: "anna.muster@example.org", lastName: "Beispiel"));

        var user = await FindBySubjectAsync("s-anna");
        Assert.Equal(("anna.muster@example.org", "Beispiel"), (user!.Email, user.LastName));
    }

    [Fact]
    public async Task Missing_claim_keeps_stored_value()
    {
        await SyncAsync(Anna());

        await SyncAsync(("sub", "s-anna"), ("preferred_username", "anna"));

        var user = await FindBySubjectAsync("s-anna");
        Assert.Equal(("anna@example.org", "Anna", "Muster"), (user!.Email, user.FirstName, user.LastName));
    }

    [Fact]
    public async Task Account_is_found_by_subject_after_user_name_and_email_change()
    {
        var created = (await SyncAsync(Anna())).User!;

        var result = await SyncAsync(("sub", "s-anna"), ("preferred_username", "anna2"), ("email", "new@example.org"));

        Assert.Equal(created.Id, result.User!.Id);
        Assert.Equal(("anna2", "new@example.org"), (result.User.UserName, result.User.Email));
    }

    [Fact]
    public async Task Existing_local_account_with_same_user_name_is_not_taken_over()
    {
        var local = await _f.CreateUserAsync("anna", email: "other@example.org");

        var result = await SyncAsync(Anna());

        Assert.Equal((null, SignInFailureReasons.AccountConflict, "anna"), (result.User, result.FailureReason, result.UserName));
        Assert.Null(await FindBySubjectAsync("s-anna"));
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var stored = await users.FindByIdAsync(local.Id);
        Assert.Equal((LoginMethod.Password, "other@example.org"), (stored!.LoginMethod, stored.Email));
        Assert.Empty(await users.GetLoginsAsync(stored));
    }

    [Fact]
    public async Task Existing_account_with_same_email_in_other_case_is_not_taken_over()
    {
        await _f.CreateUserAsync("someone", email: "Anna@Example.org");

        var result = await SyncAsync(Anna());

        Assert.Equal(SignInFailureReasons.AccountConflict, result.FailureReason);
        Assert.Null(await FindBySubjectAsync("s-anna"));
    }

    [Fact]
    public async Task Colliding_email_change_keeps_old_value()
    {
        await SyncAsync(Anna());
        await _f.CreateUserAsync("ben", email: "ben@example.org");

        var result = await SyncAsync(Anna(email: "ben@example.org", lastName: "Neu"));

        Assert.Equal(("anna@example.org", "Neu"), (result.User!.Email, result.User.LastName));
        Assert.Contains(_f.Logs, l => l.Contains("Email of OIDC user anna not changed"));
    }

    [Fact]
    public async Task Locked_out_account_is_not_updated()
    {
        var user = (await SyncAsync(Anna())).User!;
        using (var scope = _f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var stored = (await users.FindByIdAsync(user.Id))!;
            await users.SetLockoutEnabledAsync(stored, true);
            await users.SetLockoutEndDateAsync(stored, DateTimeOffset.UtcNow.AddDays(1));
        }

        var result = await SyncAsync(Anna(lastName: "Neu"));

        Assert.Equal("Muster", (await FindBySubjectAsync("s-anna"))!.LastName);
        Assert.NotNull(result.User);
    }

    [Fact]
    public async Task Unverified_email_is_not_stored()
    {
        await SyncAsync(Anna());

        await SyncAsync(("sub", "s-anna"), ("preferred_username", "anna"), ("email", "other@example.org"), ("email_verified", "false"));

        Assert.Equal("anna@example.org", (await FindBySubjectAsync("s-anna"))!.Email);
    }

    [Fact]
    public async Task Failed_link_leaves_no_account()
    {
        var owner = await _f.CreateUserAsync("owner");
        using var scope = _f.Services.CreateScope();
        var users = (SlotterUserManager)scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await users.AddLoginAsync((await users.FindByIdAsync(owner.Id))!, new UserLoginInfo(OidcOptions.Scheme, "s1", null))).Succeeded);

        var result = await users.CreateWithLoginAsync(new ApplicationUser { UserName = "anna" }, new UserLoginInfo(OidcOptions.Scheme, "s1", null));

        Assert.False(result.Succeeded);
        Assert.Null(await users.FindByNameAsync("anna"));
        Assert.DoesNotContain(await _f.EventsAsync(), e => e.Type == EventTypes.Authentication.AccountCreated && e.SubjectName == "anna");
    }

    private async Task<string?> StudentNumberAsync(string userId)
    {
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (await db.UserAttributeValues.AsNoTracking().SingleOrDefaultAsync(v => v.UserId == userId && v.Key == "student-number"))?.Value;
    }

    [Fact]
    public async Task Mapped_attribute_is_set_updated_and_cleared_from_the_claim()
    {
        var user = (await SyncAsync([.. Anna(), ("student_id", "123456")])).User!;
        Assert.Equal("123456", await StudentNumberAsync(user.Id));

        await SyncAsync([.. Anna(), ("student_id", "654321")]);
        Assert.Equal("654321", await StudentNumberAsync(user.Id));

        await SyncAsync(Anna());
        Assert.Null(await StudentNumberAsync(user.Id));
    }
}
