using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authentication;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Authorization;
using Slotter.Users;

namespace Slotter.Tests.Users;

public sealed class UserAdminServiceTests : IDisposable
{
    private const string Password = "Secret-123";

    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly UserAdminService _service;
    private readonly RoleService _roles;
    private ApplicationUser _admin = null!;

    public UserAdminServiceTests()
    {
        _scope = _f.Services.CreateScope();
        _service = _scope.ServiceProvider.GetRequiredService<UserAdminService>();
        _roles = _f.Roles(_scope);
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private ClaimsPrincipal Admin => AccessControlFixture.Principal(_admin);

    private async Task InitAsync() => _admin = await _f.CreateUserAsync("admin", "Ada", "Admin", "admin@example.org");

    private static UserInput Input(string userName, string? email = null, params string[] roleIds) => new()
    {
        UserName = userName,
        Email = email ?? $"{userName}@example.org",
        FirstName = "Ben",
        LastName = "Meier",
        RoleIds = roleIds,
    };

    private async Task<string> CreateAsync(string userName, string? password = Password, ClaimsPrincipal? actor = null, params string[] roleIds)
    {
        var result = await _service.CreateAsync(actor ?? Admin, Input(userName, null, roleIds), password);
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code + i.Message)));
        return result.Id!;
    }

    private async Task<string> RoleAsync(string name, params string[] permissions)
    {
        var result = await _roles.SaveAsync(Admin, null, name, permissions);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors));
        return result.Id!;
    }

    /// <summary>A user holding exactly <paramref name="permissions"/> through one role.</summary>
    private async Task<(ApplicationUser User, ClaimsPrincipal Principal)> StaffAsync(string userName, params string[] permissions)
    {
        var roleId = await RoleAsync($"Role of {userName}", permissions);
        var id = await CreateAsync(userName, roleIds: roleId);
        var user = await LoadAsync(id);
        return (user!, AccessControlFixture.Principal(user!));
    }

    private async Task<ApplicationUser?> LoadAsync(string id)
    {
        using var scope = _f.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(id);
    }

    private async Task<bool> CheckPasswordAsync(string id, string password)
    {
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await users.CheckPasswordAsync((await users.FindByIdAsync(id))!, password);
    }

    [Fact]
    public async Task Unknown_account_is_not_found()
    {
        await InitAsync();

        Assert.Equal(UserIssueCodes.NotFound, Assert.Single((await _service.UpdateAsync(Admin, "missing", Input("x"))).Issues).Code);
        Assert.Equal(UserIssueCodes.NotFound, Assert.Single((await _service.SetDeactivatedAsync(Admin, "missing", true)).Issues).Code);
        Assert.Equal(UserIssueCodes.NotFound, Assert.Single((await _service.DeleteOwnAccountAsync("missing")).Issues).Code);
        Assert.Equal(UserIssueCodes.NotFound, Assert.Single((await _service.SetPasswordAsync(Admin, "missing", "Other-456")).Issues).Code);
        Assert.Equal(UserIssueCodes.PasswordRequired, Assert.Single((await _service.SetPasswordAsync(Admin, "missing", "")).Issues).Code);
    }

    [Fact]
    public async Task Setting_the_current_state_again_changes_nothing()
    {
        await InitAsync();
        var id = await CreateAsync("ben");
        Assert.True((await _service.SetDeactivatedAsync(Admin, id, true)).Succeeded);
        var events = (await _f.EventsAsync()).Count;

        Assert.True((await _service.SetDeactivatedAsync(Admin, id, true)).Succeeded);

        Assert.Equal(events, (await _f.EventsAsync()).Count);
    }

    [Fact]
    public async Task Own_account_cannot_be_deactivated()
    {
        await InitAsync();

        Assert.Equal(UserIssueCodes.OwnAccount, Assert.Single((await _service.SetDeactivatedAsync(Admin, _admin.Id, true)).Issues).Code);
    }

    [Fact]
    public async Task Create_with_password_sends_no_email()
    {
        await InitAsync();
        var id = await CreateAsync("ben");

        var user = await LoadAsync(id);
        Assert.True(user!.EmailConfirmed);
        Assert.Equal(LoginMethod.Password, user.LoginMethod);
        Assert.True(await CheckPasswordAsync(id, Password));
        Assert.Empty(_f.Invitations.Sent);
        var created = (await _f.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.AccountCreated);
        Assert.Equal(("admin", "ben", InvitationStates.None), (created.ActorName, created.SubjectName, created.Details[EventDetailKeys.Invitation]));
    }

    [Fact]
    public async Task Create_with_invitation_has_no_password_and_link_sets_one()
    {
        await InitAsync();
        var result = await _service.CreateAsync(Admin, Input("ben"), null);
        Assert.True(result.Succeeded);
        Assert.True(result.EmailSent);

        var user = await LoadAsync(result.Id!);
        Assert.Null(user!.PasswordHash);
        var (userName, email, link) = Assert.Single(_f.Invitations.Sent);
        Assert.Equal(("ben", "ben@example.org"), (userName, email));
        Assert.StartsWith("account/reset-password?code=", link);
        Assert.EndsWith("&invitation=true", link); // first password: the page asks for the legal documents

        var token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(link!["account/reset-password?code=".Length..^"&invitation=true".Length]));
        using var scope = _f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await users.ResetPasswordAsync((await users.FindByIdAsync(user.Id))!, token, Password)).Succeeded);
        Assert.True(await CheckPasswordAsync(user.Id, Password));
        Assert.Equal(InvitationStates.Sent,
            (await _f.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.AccountCreated).Details[EventDetailKeys.Invitation]);
    }

    [Fact]
    public async Task Failed_invitation_keeps_account()
    {
        await InitAsync();
        _f.Invitations.Succeed = false;
        var result = await _service.CreateAsync(Admin, Input("ben"), null);

        Assert.NotNull(result.Id);
        Assert.False(result.EmailSent);
        Assert.NotNull(await LoadAsync(result.Id!));
    }

    [Theory]
    [InlineData("admin", "x@example.org", UserIssueCodes.UserNameInUse)]
    [InlineData("ben", "ADMIN@example.org", UserIssueCodes.EmailInUse)]
    [InlineData("ben", "no-email", UserIssueCodes.EmailInvalid)]
    [InlineData("", "x@example.org", UserIssueCodes.UserNameRequired)]
    public async Task Invalid_input_is_rejected(string userName, string email, string code)
    {
        await InitAsync();
        var result = await _service.CreateAsync(Admin, Input(userName, email), Password);

        Assert.Contains(result.Issues, i => i.Code == code);
        Assert.Null(result.Id);
    }

    [Fact]
    public async Task Weak_password_is_rejected_at_the_password_field()
    {
        await InitAsync();
        var result = await _service.CreateAsync(Admin, Input("ben"), "123");

        Assert.False(result.Succeeded);
        Assert.All(result.Issues, i => Assert.Equal(UserFields.Password, i.Field));
        using var scope = _f.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("ben"));
    }

    [Fact]
    public async Task User_without_permission_is_rejected()
    {
        await InitAsync();
        var (_, staff) = await StaffAsync("hiwi", Permissions.ViewEventLog);

        Assert.Equal(UserIssueCodes.NotPermitted, (await _service.CreateAsync(staff, Input("ben"), Password)).Issues[0].Code);
        Assert.Equal(0, (await _service.ListAsync(staff, null, UserStatusFilter.All, 0)).Total);
    }

    [Fact]
    public async Task Update_changes_fields_and_records_them()
    {
        await InitAsync();
        var id = await CreateAsync("ben");
        var input = Input("ben");
        input.LastName = "Miller";
        input.RoleIds = null;

        Assert.True((await _service.UpdateAsync(Admin, id, input)).Succeeded);

        Assert.Equal("Miller", (await LoadAsync(id))!.LastName);
        var changed = (await _f.EventsAsync()).Single(e => e.Type == EventTypes.Authentication.AccountChanged);
        Assert.Equal("LastName", changed.Details[EventDetailKeys.Fields]);
    }

    [Theory]
    [InlineData(LoginMethod.Ldap)]
    [InlineData(LoginMethod.Oidc)]
    public async Task External_profile_cannot_be_changed_or_get_a_password(LoginMethod method)
    {
        await InitAsync();
        using (var scope = _f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser
                { UserName = "jdoe", Email = "jdoe@example.org", LoginMethod = method })).Succeeded);
        }

        var details = (await _service.ListAsync(Admin, "jdoe", UserStatusFilter.All, 0)).Items.Single();
        var input = Input("jdoe", "other@example.org");
        input.RoleIds = null;

        Assert.Equal(UserIssueCodes.ExternalProfile, (await _service.UpdateAsync(Admin, details.Id, input)).Issues[0].Code);
        Assert.Equal(UserIssueCodes.ExternalProfile, (await _service.SetPasswordAsync(Admin, details.Id, Password)).Issues[0].Code);
        Assert.Equal(UserIssueCodes.ExternalProfile, (await _service.SendSetPasswordEmailAsync(Admin, details.Id)).Issues[0].Code);
    }

    [Fact]
    public async Task Set_password_replaces_old_one()
    {
        await InitAsync();
        var id = await CreateAsync("ben");

        Assert.True((await _service.SetPasswordAsync(Admin, id, "Other-456")).Succeeded);

        Assert.False(await CheckPasswordAsync(id, Password));
        Assert.True(await CheckPasswordAsync(id, "Other-456"));
        var events = await _f.EventsAsync();
        Assert.Contains(events, e => e.Type == EventTypes.Authentication.PasswordSetByAdmin);
        Assert.DoesNotContain(events.SelectMany(e => e.Details.Values), v => v.Contains("Other-456"));
    }

    [Fact]
    public async Task Set_password_email_keeps_current_password()
    {
        await InitAsync();
        var id = await CreateAsync("ben");

        var result = await _service.SendSetPasswordEmailAsync(Admin, id);

        Assert.True(result.EmailSent);
        Assert.True(await CheckPasswordAsync(id, Password));
        Assert.StartsWith("account/reset-password?code=", Assert.Single(_f.Invitations.Sent).Link);
    }

    [Fact]
    public async Task Own_account_can_be_edited_but_not_deleted_or_deactivated()
    {
        await InitAsync();
        var input = Input("admin", "admin@example.org");
        input.LastName = "Lovelace";
        input.RoleIds = null;

        Assert.True((await _service.UpdateAsync(Admin, _admin.Id, input)).Succeeded);
        Assert.Equal(UserIssueCodes.OwnAccount, (await _service.DeleteAsync(Admin, _admin.Id, false)).Issues[0].Code);
        Assert.Equal(UserIssueCodes.OwnAccount, (await _service.SetDeactivatedAsync(Admin, _admin.Id, true)).Issues[0].Code);
    }

    [Fact]
    public async Task Account_actions_need_all_permissions_of_the_target()
    {
        await InitAsync();
        var (_, hiwi) = await StaffAsync("hiwi", Permissions.ManageUsers);

        Assert.Equal(UserIssueCodes.MissingPermissions, (await _service.SetPasswordAsync(hiwi, _admin.Id, "Other-456")).Issues[0].Code);
        Assert.Equal(UserIssueCodes.MissingPermissions, (await _service.SetDeactivatedAsync(hiwi, _admin.Id, true)).Issues[0].Code);
        Assert.Equal(UserIssueCodes.MissingPermissions, (await _service.DeleteAsync(hiwi, _admin.Id, false)).Issues[0].Code);

        var input = Input("admin", "admin@example.org");
        input.LastName = "Changed";
        input.RoleIds = null;
        Assert.True((await _service.UpdateAsync(hiwi, _admin.Id, input)).Succeeded);

        var ben = await CreateAsync("ben");
        Assert.True((await _service.SetPasswordAsync(hiwi, ben, "Other-456")).Succeeded);
    }

    [Fact]
    public async Task Roles_need_manage_roles_and_held_permissions()
    {
        await InitAsync();
        var logReaders = await RoleAsync("Log readers", Permissions.ViewEventLog);
        var hours = await RoleAsync("Opening hours", Permissions.ManageOpeningHours);
        var (_, usersOnly) = await StaffAsync("hiwi", Permissions.ManageUsers);
        var (_, manager) = await StaffAsync("lead", Permissions.ManageUsers, Permissions.ManageRoleMembers, Permissions.ViewEventLog);

        Assert.Equal(UserIssueCodes.RolesNotPermitted, (await _service.CreateAsync(usersOnly, Input("a", null, logReaders), Password)).Issues[0].Code);
        Assert.Equal(UserIssueCodes.MissingPermissions, (await _service.CreateAsync(manager, Input("b", null, hours), Password)).Issues[0].Code);
        Assert.Equal(new UserIssue(UserIssueCodes.Identity, Message: "Role_Err_AdministratorsOnly"),
            (await _service.CreateAsync(manager, Input("c", null, await _f.AdministratorRoleIdAsync()), Password)).Issues[0]);
        Assert.Equal(UserIssueCodes.ImplicitRole,
            (await _service.CreateAsync(manager, Input("e", null, BuiltInRoles.SignedInUsersId), Password)).Issues[0].Code);
        Assert.Equal(UserIssueCodes.ImplicitRole,
            (await _service.CreateAsync(Admin, Input("f", null, BuiltInRoles.SignedInUsersId), Password)).Issues[0].Code);

        var id = await CreateAsync("d", actor: manager, roleIds: logReaders);
        Assert.True(await _f.IsInRoleAsync((await LoadAsync(id))!, "Log readers"));
        Assert.Contains(await _f.EventsAsync(), e => e.Type == EventTypes.Roles.MemberAdded && e.SubjectName == "d");
    }

    [Fact]
    public async Task Role_service_only_passes_on_held_permissions()
    {
        await InitAsync();
        var (_, manager) = await StaffAsync("lead", Permissions.ManageRoles, Permissions.ManageRoleMembers, Permissions.ViewEventLog);
        var hours = await RoleAsync("Opening hours", Permissions.ManageOpeningHours);
        var ben = await CreateAsync("ben");

        Assert.True((await _roles.SaveAsync(manager, null, "Log readers", [Permissions.ViewEventLog])).Succeeded);
        Assert.Equal([RoleIssueCodes.MissingPermissions], (await _roles.SaveAsync(manager, null, "More", [Permissions.ManageOpeningHours])).Errors);
        Assert.Equal([RoleIssueCodes.MissingPermissions], (await _roles.SaveAsync(manager, hours, "Renamed", [])).Errors);
        Assert.Equal([RoleIssueCodes.MissingPermissions], (await _roles.AddMemberAsync(manager, hours, ben)).Errors);
        Assert.Equal([RoleIssueCodes.MissingPermissions], (await _roles.DeleteAsync(manager, hours)).Errors);
    }

    [Fact]
    public async Task Deactivated_user_cannot_sign_in_until_reactivated()
    {
        await InitAsync();
        var id = await CreateAsync("ben");
        var stampBefore = (await LoadAsync(id))!.SecurityStamp;
        ClaimsPrincipal session;
        using (var scope = _f.Services.CreateScope())
        {
            session = await scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>().CreateUserPrincipalAsync((await LoadAsync(id))!);
        }

        Assert.True((await _service.SetDeactivatedAsync(Admin, id, true)).Succeeded);

        // Cookie validation (every minute) rejects the existing session.
        using (var scope = _f.Services.CreateScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>().ValidateSecurityStampAsync(session));
        }

        var user = (await LoadAsync(id))!;
        Assert.True(user.IsDeactivated);
        Assert.NotEqual(stampBefore, user.SecurityStamp);
        using (var scope = _f.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            Assert.True((await signIn.PasswordSignInAsync(user, Password, false, false)).IsNotAllowed);
        }

        Assert.Equal(SignInFailureReasons.Deactivated,
            (await _f.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.SignInFailed).Details[EventDetailKeys.Reason]);

        // A wrong password must not reveal that the account exists and is deactivated.
        using (var scope = _f.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            var wrong = await signIn.PasswordSignInAsync(user, "Wrong-999", false, false);
            Assert.False(wrong.IsNotAllowed || wrong.Succeeded);
        }

        Assert.Equal(SignInFailureReasons.WrongPassword,
            (await _f.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.SignInFailed).Details[EventDetailKeys.Reason]);

        Assert.True((await _service.SetDeactivatedAsync(Admin, id, false)).Succeeded);
        using (var scope = _f.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            Assert.True((await signIn.PasswordSignInAsync((await LoadAsync(id))!, Password, false, false)).Succeeded);
        }

        var types = (await _f.EventsAsync()).Select(e => e.Type).ToList();
        Assert.Contains(EventTypes.Authentication.AccountDeactivated, types);
        Assert.Contains(EventTypes.Authentication.AccountReactivated, types);
    }

    [Fact]
    public async Task Last_active_administrator_cannot_be_deactivated()
    {
        await InitAsync();
        var other = await CreateAsync("second", roleIds: await _f.AdministratorRoleIdAsync());
        var otherPrincipal = AccessControlFixture.Principal((await LoadAsync(other))!);

        Assert.True((await _service.SetDeactivatedAsync(otherPrincipal, _admin.Id, true)).Succeeded);
        Assert.True((await _service.SetDeactivatedAsync(otherPrincipal, _admin.Id, false)).Succeeded);

        // "admin" deactivates "second"; then "second" is the only other administrator and cannot deactivate "admin".
        Assert.True((await _service.SetDeactivatedAsync(Admin, other, true)).Succeeded);
        Assert.Equal(UserIssueCodes.LastAdministrator, (await _service.SetDeactivatedAsync(otherPrincipal, _admin.Id, true)).Issues[0].Code);
        Assert.False((await LoadAsync(_admin.Id))!.IsDeactivated);
    }

    [Fact]
    public async Task Delete_calls_participants_with_choice_and_records_it()
    {
        await InitAsync();
        var participant = new RecordingParticipant();
        using var services = WithParticipant(participant, out var service);
        var id = await CreateAsync("ben");

        Assert.True((await service.DeleteAsync(Admin, id, deleteOwnedData: true)).Succeeded);

        Assert.Equal([("ben", true)], participant.Calls);
        Assert.Null(await LoadAsync(id));
        var deleted = (await _f.EventsAsync()).Last(e => e.Type == EventTypes.Authentication.AccountDeleted);
        Assert.Equal(("admin", OwnedDataStates.Deleted), (deleted.ActorName, deleted.Details[EventDetailKeys.OwnedData]));
    }

    [Fact]
    public async Task Failing_participant_keeps_account()
    {
        await InitAsync();
        using var services = WithParticipant(new RecordingParticipant { Throw = true }, out var service);
        var id = await CreateAsync("ben");

        Assert.Equal(UserIssueCodes.DeletionFailed, (await service.DeleteAsync(Admin, id, false)).Issues[0].Code);
        Assert.NotNull(await LoadAsync(id));
    }

    [Fact]
    public async Task Deleting_last_active_administrator_is_rejected_inside_transaction()
    {
        await InitAsync();
        var second = await CreateAsync("second", roleIds: await _f.AdministratorRoleIdAsync());
        Assert.True((await _service.SetDeactivatedAsync(Admin, second, true)).Succeeded);

        // "second" still has a session (up to one minute) and tries to delete the only active administrator.
        var result = await _service.DeleteAsync(AccessControlFixture.Principal((await LoadAsync(second))!), _admin.Id, false);

        Assert.Equal(UserIssueCodes.LastAdministrator, result.Issues[0].Code);
        Assert.NotNull(await LoadAsync(_admin.Id));
    }

    [Fact]
    public async Task Removing_last_active_administrator_from_role_is_rejected()
    {
        await InitAsync();
        var adminRole = await _f.AdministratorRoleIdAsync();
        var second = await CreateAsync("second", roleIds: adminRole);
        Assert.True((await _service.SetDeactivatedAsync(Admin, second, true)).Succeeded);

        var result = await _roles.RemoveMemberAsync(AccessControlFixture.Principal((await LoadAsync(second))!), adminRole, _admin.Id);

        Assert.Equal([RoleIssueCodes.LastAdministrator], result.Errors);
        Assert.True(await _f.IsInRoleAsync((await LoadAsync(_admin.Id))!, Roles.Administrator));
    }

    [Fact]
    public async Task Email_of_more_privileged_account_cannot_be_changed()
    {
        await InitAsync();
        var (_, hiwi) = await StaffAsync("hiwi", Permissions.ManageUsers);
        var input = Input("admin", "hiwi-owned@example.org");
        input.RoleIds = null;

        Assert.Equal(UserIssueCodes.MissingPermissions, (await _service.UpdateAsync(hiwi, _admin.Id, input)).Issues[0].Code);
        Assert.Equal("admin@example.org", (await LoadAsync(_admin.Id))!.Email);

        input.UserName = "admin2";
        input.Email = "admin@example.org";
        Assert.Equal(UserIssueCodes.MissingPermissions, (await _service.UpdateAsync(hiwi, _admin.Id, input)).Issues[0].Code);
    }

    [Fact]
    public async Task Email_change_of_other_account_invalidates_reset_tokens()
    {
        await InitAsync();
        var ben = await CreateAsync("ben");
        string token;
        using (var scope = _f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            token = await users.GeneratePasswordResetTokenAsync((await users.FindByIdAsync(ben))!);
        }

        var input = Input("ben", "ben.new@example.org");
        input.RoleIds = null;
        Assert.True((await _service.UpdateAsync(Admin, ben, input)).Succeeded);

        using (var scope = _f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.False((await users.ResetPasswordAsync((await users.FindByIdAsync(ben))!, token, "Other-456")).Succeeded);
        }
    }

    [Fact]
    public async Task Administrator_accounts_need_an_administrator()
    {
        await InitAsync();
        var (_, staff) = await StaffAsync("staff", Permissions.All.ToArray());

        Assert.False(await _service.CanManageAccountAsync(staff, _admin.Id));
        Assert.Equal(UserIssueCodes.MissingPermissions, (await _service.SetPasswordAsync(staff, _admin.Id, "Other-456")).Issues[0].Code);
        Assert.True(await _service.CanManageAccountAsync(Admin, _admin.Id));
    }

    [Fact]
    public async Task List_filters_by_term_and_status()
    {
        await InitAsync();
        await CreateAsync("jdoe");
        var ben = await CreateAsync("ben");
        await _service.SetDeactivatedAsync(Admin, ben, true);

        Assert.Equal(["admin", "ben", "jdoe"], (await _service.ListAsync(Admin, null, UserStatusFilter.All, 0)).Items.Select(u => u.UserName));
        Assert.Equal(["jdoe"], (await _service.ListAsync(Admin, "jdo", UserStatusFilter.All, 0)).Items.Select(u => u.UserName));
        Assert.Equal(["ben"], (await _service.ListAsync(Admin, null, UserStatusFilter.Deactivated, 0)).Items.Select(u => u.UserName));
        Assert.Equal(["Administrator"], (await _service.ListAsync(Admin, "admin", UserStatusFilter.Active, 0)).Items.Single().Roles);
    }

    [Fact]
    public async Task List_sorts_by_column_with_missing_values_last()
    {
        await InitAsync();
        var zoe = await _f.CreateUserAsync("zoe", "Zoe", "Zimmer", "a@example.org");
        var bob = await _f.CreateUserAsync("bob", "Bob", "Baker");
        await _f.CreateUserAsync("ann", "anna");
        await _f.CreateUserAsync("aerger", lastName: "Ärger");
        await _f.CreateUserAsync("nobody");
        await using (var db = await _f.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await db.Users.Where(u => u.Id == zoe.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.LastActivityAt, new DateTime(2027, 1, 1)));
            await db.Users.Where(u => u.Id == _admin.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.LastActivityAt, new DateTime(2027, 2, 1)));
        }

        async Task<string[]> Sorted(UserSortField field, bool descending) =>
            (await _service.ListAsync(Admin, null, UserStatusFilter.All, 0, new UserSort(field, descending))).Items.Select(u => u.UserName).ToArray();

        Assert.Equal(["admin", "aerger", "ann", "bob", "nobody", "zoe"], await Sorted(UserSortField.UserName, false));
        Assert.Equal(["zoe", "nobody", "bob", "ann", "aerger", "admin"], await Sorted(UserSortField.UserName, true));
        // Sorted by the shown name ("Ada Admin", "anna", "Ärger", ...), ignoring case and accents; no name last.
        Assert.Equal(["admin", "ann", "aerger", "bob", "zoe", "nobody"], await Sorted(UserSortField.Name, false));
        Assert.Equal(["zoe", "bob", "aerger", "ann", "admin", "nobody"], await Sorted(UserSortField.Name, true));
        Assert.Equal(["zoe", "admin", "aerger", "ann", "bob", "nobody"], await Sorted(UserSortField.Email, false));
        Assert.Equal(["admin", "zoe", "aerger", "ann", "bob", "nobody"], await Sorted(UserSortField.Email, true));
        Assert.Equal(["zoe", "admin", "aerger", "ann", "bob", "nobody"], await Sorted(UserSortField.LastActivity, false));
        Assert.Equal(["admin", "zoe", "aerger", "ann", "bob", "nobody"], await Sorted(UserSortField.LastActivity, true));
    }

    [Fact]
    public async Task Without_local_sign_in_password_accounts_and_actions_are_rejected()
    {
        await InitAsync();
        var ben = await CreateAsync("ben");
        var service = new UserAdminService(_f.Services.GetRequiredService<IServiceScopeFactory>(),
            _scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>(),
            _scope.ServiceProvider.GetRequiredService<PermissionStore>(), _roles, _scope.ServiceProvider.GetRequiredService<UserAttributeCatalog>(),
            _scope.ServiceProvider.GetRequiredService<IEventRecorder>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<UserAdminService>.Instance,
            ActivatorUtilities.CreateInstance<SignInModes>(_scope.ServiceProvider,
                Microsoft.Extensions.Options.Options.Create(new Slotter.Configuration.AccountOptions { AllowLocalSignIn = false })));

        Assert.False(service.LocalSignInAllowed);
        Assert.Equal(UserIssueCodes.LocalSignInDisabled, (await service.CreateAsync(Admin, Input("carl"), Password)).Issues.Single().Code);
        Assert.Equal(UserIssueCodes.LocalSignInDisabled, (await service.CreateAsync(Admin, Input("carl"), null)).Issues.Single().Code);
        Assert.Equal(UserIssueCodes.LocalSignInDisabled, (await service.SetPasswordAsync(Admin, ben, "Other-123")).Issues.Single().Code);
        Assert.Equal(UserIssueCodes.LocalSignInDisabled, (await service.SendSetPasswordEmailAsync(Admin, ben)).Issues.Single().Code);
        Assert.True((await service.UpdateAsync(Admin, ben, Input("ben", "ben.new@example.org"))).Succeeded);
        Assert.True((await service.DeleteAsync(Admin, ben, deleteOwnedData: false)).Succeeded);
        Assert.Null(await _f.Services.CreateScope().ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByNameAsync("carl"));
    }

    /// <summary>Service provider of the fixture plus <paramref name="participant"/>, sharing the fixture's database.</summary>
    private IDisposable WithParticipant(IUserDeletionParticipant participant, out UserAdminService service)
    {
        var scope = _f.Services.CreateScope();
        var scopeFactory = new ParticipantScopeFactory(_f.Services.GetRequiredService<IServiceScopeFactory>(), participant);
        service = new UserAdminService(scopeFactory, scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>(),
            scope.ServiceProvider.GetRequiredService<PermissionStore>(), _roles, scope.ServiceProvider.GetRequiredService<UserAttributeCatalog>(),
            scope.ServiceProvider.GetRequiredService<IEventRecorder>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<UserAdminService>.Instance,
            scope.ServiceProvider.GetRequiredService<SignInModes>());
        return scope;
    }

    private sealed class RecordingParticipant : IUserDeletionParticipant
    {
        public List<(string UserName, bool DeleteOwnedData)> Calls { get; } = [];
        public bool Throw { get; init; }

        public Task OnDeletingAsync(ApplicationDbContext db, ApplicationUser user, bool deleteOwnedData, CancellationToken ct)
        {
            if (Throw)
            {
                throw new InvalidOperationException("participant failed");
            }

            Calls.Add((user.UserName!, deleteOwnedData));
            return Task.CompletedTask;
        }
    }

    /// <summary>Adds one deletion participant to every scope created by the inner factory.</summary>
    private sealed class ParticipantScopeFactory(IServiceScopeFactory inner, IUserDeletionParticipant participant) : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => new Scope(inner.CreateScope(), participant);

        private sealed class Scope(IServiceScope inner, IUserDeletionParticipant participant) : IServiceScope, IServiceProvider
        {
            public IServiceProvider ServiceProvider => this;

            public object? GetService(Type serviceType) =>
                serviceType == typeof(IEnumerable<IUserDeletionParticipant>) ? new[] { participant } : inner.ServiceProvider.GetService(serviceType);

            public void Dispose() => inner.Dispose();
        }
    }
}
