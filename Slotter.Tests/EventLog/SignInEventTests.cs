using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authentication;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.EventLog;

public sealed class SignInEventTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly SlotterSignInManager _signIn;
    private readonly UserManager<ApplicationUser> _users;

    public SignInEventTests()
    {
        _scope = _f.Services.CreateScope();
        _scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = _scope.ServiceProvider };
        _signIn = (SlotterSignInManager)_scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        _users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private async Task<ApplicationUser> CreateAsync(string userName, string password)
    {
        var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.org", EmailConfirmed = true };
        Assert.True((await _users.CreateAsync(user, password)).Succeeded);
        return user;
    }

    private async Task<List<EventLogEntry>> SignInEventsAsync() =>
        (await _f.EventsAsync()).Where(e => e.Type is not (EventTypes.Authentication.AccountCreated or EventTypes.Authentication.AccountDeleted)).ToList();

    [Fact]
    public async Task Password_sign_in_is_recorded_without_password()
    {
        var user = await CreateAsync("anna", "Secret-123");
        Assert.True((await _signIn.PasswordSignInAsync(user, "Secret-123", false, false)).Succeeded);
        Assert.False((await _signIn.PasswordSignInAsync(user, "Wrong-123", false, false)).Succeeded);

        var events = await SignInEventsAsync();
        Assert.Equal(
            [(EventTypes.Authentication.SignInSucceeded, EventLevel.Information, "anna", SignInMethods.Local),
                (EventTypes.Authentication.SignInFailed, EventLevel.Warning, null, SignInMethods.Local)],
            events.Select(e => (e.Type, e.Level, e.ActorName, e.Details[EventDetailKeys.Method])));
        Assert.Equal(SignInFailureReasons.WrongPassword, events[1].Details[EventDetailKeys.Reason]);
        Assert.All(events, e => Assert.Equal(("anna", user.Id), (e.SubjectName, e.SubjectId)));
        Assert.DoesNotContain(events.SelectMany(e => e.Details.Values), v => v.Contains("Secret") || v.Contains("Wrong-123"));
    }

    [Fact]
    public async Task Ldap_and_external_methods_are_recorded()
    {
        var user = await CreateAsync("anna", "Secret-123");
        await _signIn.SignInAsync(user, false, SlotterSignInManager.LdapAuthenticationMethod);
        await _signIn.SignInAsync(user, false, "GitHub");

        Assert.Equal([SignInMethods.Ldap, "GitHub"], (await SignInEventsAsync()).Select(e => e.Details[EventDetailKeys.Method]));
    }

    [Fact]
    public async Task Refresh_is_not_a_sign_in()
    {
        var user = await CreateAsync("anna", "Secret-123");
        await _signIn.SignInAsync(user, false);
        _scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext!.User =
            await _signIn.CreateUserPrincipalAsync(user);
        await _signIn.RefreshSignInAsync(user);

        Assert.Single(await SignInEventsAsync());
    }

    [Fact]
    public async Task Unknown_user_is_recorded_with_entered_name()
    {
        await _signIn.RecordSignInFailedAsync("nobody", SignInMethods.Local, SignInFailureReasons.UnknownUser);
        var e = Assert.Single(await SignInEventsAsync());
        Assert.Equal((null, null, "nobody", SignInFailureReasons.UnknownUser),
            (e.ActorName, e.SubjectName, e.Details[EventDetailKeys.UserName], e.Details[EventDetailKeys.Reason]));
    }

    [Fact]
    public async Task Entered_name_is_truncated()
    {
        await _signIn.RecordSignInFailedAsync(new string('x', 5000), SignInMethods.Local, SignInFailureReasons.UnknownUser);
        var e = Assert.Single(await SignInEventsAsync());
        Assert.Equal(EventLogEntry.DetailValueMaxLength, e.Details[EventDetailKeys.UserName].Length);
        Assert.DoesNotContain(_f.Logs, l => l.Contains(new string('x', EventLogEntry.DetailValueMaxLength + 1)));
    }

    [Fact]
    public async Task Locked_out_account_is_recorded()
    {
        var user = await CreateAsync("anna", "Secret-123");
        await _users.SetLockoutEnabledAsync(user, true);
        await _users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddDays(1));

        Assert.True((await _signIn.PasswordSignInAsync(user, "Secret-123", false, false)).IsLockedOut);
        var e = Assert.Single(await SignInEventsAsync());
        Assert.Equal((EventTypes.Authentication.LockedOut, EventLevel.Warning), (e.Type, e.Level));
    }
}
