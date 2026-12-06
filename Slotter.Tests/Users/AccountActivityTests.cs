using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Authentication;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Resources;
using Slotter.Tests.Authorization;
using Slotter.Users;

namespace Slotter.Tests.Users;

public sealed class AccountActivityTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;

    public AccountActivityTests()
    {
        _scope = _f.Services.CreateScope();
        _scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = _scope.ServiceProvider };
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private async Task<ApplicationUser> LoadAsync(string id)
    {
        await using var db = await _scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == id);
    }

    [Fact]
    public async Task Creation_time_is_stored_and_sign_in_sets_activity()
    {
        var created = _f.Time.GetUtcNow().UtcDateTime;
        var users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = "anna", Email = "anna@example.org", EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, "Secret-123")).Succeeded);
        Assert.Equal((created, (DateTime?)null), ((await LoadAsync(user.Id)).CreatedAt, (await LoadAsync(user.Id)).LastActivityAt));

        _f.Time.Advance(TimeSpan.FromDays(3));
        var signIn = (SlotterSignInManager)_scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        Assert.True((await signIn.PasswordSignInAsync(user, "Secret-123", false, false)).Succeeded);

        Assert.Equal(_f.Time.GetUtcNow().UtcDateTime, (await LoadAsync(user.Id)).LastActivityAt);
    }

    [Fact]
    public async Task Requests_set_activity_once_per_day()
    {
        var user = await _f.CreateUserAsync("anna");
        var activity = _scope.ServiceProvider.GetRequiredService<AccountActivity>();
        var first = _f.Time.GetUtcNow().UtcDateTime;

        await activity.RequestAsync(user.Id);
        _f.Time.Advance(TimeSpan.FromHours(1));
        await activity.RequestAsync(user.Id);
        Assert.Equal(first, (await LoadAsync(user.Id)).LastActivityAt);

        _f.Time.Advance(TimeSpan.FromDays(20));
        await activity.RequestAsync(user.Id);
        Assert.Equal(_f.Time.GetUtcNow().UtcDateTime, (await LoadAsync(user.Id)).LastActivityAt);
    }

    [Fact]
    public async Task Deleting_an_account_removes_its_name_from_the_event_log()
    {
        var admin = await _f.CreateUserAsync("admin");
        var ben = await _f.CreateUserAsync("ben");
        var recorder = _scope.ServiceProvider.GetRequiredService<IEventRecorder>();
        await recorder.RecordAsync(new EventRecord(EventLevel.Warning, EventCategory.Authentication, EventTypes.Authentication.SignInFailed,
            Details: new Dictionary<string, string> { [EventDetailKeys.UserName] = "ben" }));
        await recorder.RecordAsync(new EventRecord(EventLevel.Information, EventCategory.Roles, EventTypes.Roles.MemberAdded,
            EventActor.From(admin), EventSubject.User(ben), new Dictionary<string, string> { [EventDetailKeys.Role] = "Staff" }));

        Assert.True((await _scope.ServiceProvider.GetRequiredService<UserAdminService>()
            .DeleteAsync(AccessControlFixture.Principal(admin), ben.Id, false)).Succeeded);

        var events = await _f.EventsAsync();
        Assert.DoesNotContain(events, e => e.ActorName == "ben" || e.SubjectName == "ben"
                                           || e.Details.GetValueOrDefault(EventDetailKeys.UserName) == "ben");
        var memberAdded = Assert.Single(events, e => e.Type == EventTypes.Roles.MemberAdded);
        Assert.Equal(("admin", null, ben.Id), (memberAdded.ActorName, memberAdded.SubjectName, memberAdded.SubjectId));
        Assert.Equal("", Assert.Single(events, e => e.Type == EventTypes.Authentication.SignInFailed).Details[EventDetailKeys.UserName]);
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        Assert.Equal("deleted user", EventText.Subject(_scope.ServiceProvider.GetRequiredService<IStringLocalizer<AppStrings>>(), memberAdded));
    }
}
