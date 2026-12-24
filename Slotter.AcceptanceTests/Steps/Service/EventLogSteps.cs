using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.EventLog;
using Slotter.OpeningHours;
using Slotter.Tests.Web;
using Slotter.Users;
using EventLogEntry = Slotter.EventLog.EventLogEntry;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// The event log through the services that record events and <see cref="EventLogQueryService"/>; sign-ins go through the sign-in
/// form over HTTP. Local accounts have the password "Secret-123".
/// </summary>
[Binding]
[Scope(Feature = "event-log")]
public sealed class EventLogSteps(SlotterDriver driver, ServiceSteps service) : IDisposable
{
    private readonly AccountClient _account = new(driver);
    private Exception? _startup;

    public void Dispose() => _account.Dispose();

    private async Task UserAsync(string userName, params string[] permissions)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, permissions.Length == 0 ? [Permissions.BookResources] : permissions, act: false);
        }
    }

    private async Task<EventLogEntry> SingleAsync(string type) => Assert.Single(await service.EventEntriesAsync(), e => e.Type == type);

    private async Task SignInAsync(string userName, string password)
    {
        await driver.AdministratorAsync();
        await _account.SignInAsync(userName, password);
    }

    private async Task DeleteAccountAsync(string userName)
    {
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<UserAdminService, UserResult>(s => s.DeleteAsync(admin, driver.User(userName).Id, false))).Succeeded);
    }

    private async Task<string> DeletedUserLineAsync(Func<string, bool> match) =>
        (await service.EventLogAsync()).Single(match);

    private static string DeletedUser => SlotterDriver.TextIn("en", "Booking_DeletedUser");

    // --- Event data ---

    [When(@"^user ""(\w+)"" adds user ""(\w+)"" to role ""(\w+)""$")]
    public async Task AddsToRole(string actor, string userName, string role)
    {
        await UserAsync(actor, Permissions.ManageRoleMembers, Permissions.ManageUsers);
        await UserAsync(userName);
        var roleId = await driver.CreateRoleAsync(role, []);
        Assert.True((await driver.WithAsync<RoleService, RoleResult>(s => s.AddMemberAsync(driver.Principal(actor), roleId, driver.User(userName).Id))).Succeeded);
    }

    [Then(@"^an event is stored with level Information, category Roles, actor ""(\w+)"", affected object of type User named ""(\w+)"", and the role name ""(\w+)"" in the details$")]
    public async Task MemberEvent(string actor, string userName, string role)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Roles && e.ActorName == actor);
        Assert.Equal((EventLevel.Information, SubjectTypes.User, userName), (entry.Level, entry.SubjectType, entry.SubjectName));
        Assert.Equal(role, entry.Details[EventDetailKeys.Role]);
    }

    [When(@"^a sign-in fails for an unknown user name$")]
    public Task UnknownUser() => SignInAsync("nobody", "Secret-123");

    [Then(@"^an event is stored without actor and with the entered user name in the details$")]
    public async Task WithoutActor()
    {
        var entry = await SingleAsync(EventTypes.Authentication.SignInFailed);
        Assert.Equal(((string?)null, (string?)null), (entry.ActorUserId, entry.ActorName));
        Assert.Equal("nobody", entry.Details[EventDetailKeys.UserName]);
    }

    // Not bound (costly, need the technical log file): "Long detail value", "Event mirrored", "Rolling file", "Unhandled exception",
    // "Database write fails". Unit tests in Slotter.Tests/EventLog cover the recorder's truncation and logging.

    [Given(@"^an event with actor ""(\w+)""$")]
    public async Task EventWithActor(string actor)
    {
        await UserAsync(actor, Permissions.ManageRoles);
        Assert.True((await driver.WithAsync<RoleService, RoleResult>(s => s.SaveAsync(driver.Principal(actor), null, "HiWi", []))).Succeeded);
    }

    [When(@"^the account ""(\w+)"" is deleted$")]
    public Task AccountDeleted(string userName) => DeleteAccountAsync(userName);

    [Then(@"^the event shows actor ""deleted user""$")]
    public async Task ActorDeleted()
    {
        var line = await DeletedUserLineAsync(l => l.Contains("HiWi", StringComparison.Ordinal));
        Assert.Equal(DeletedUser, line.Split(" | ")[1]);
        Assert.DoesNotContain("anna", line);
    }

    // --- Authentication ---

    [When(@"^a user enters a wrong password for user name ""(\w+)""$")]
    public async Task WrongPassword(string userName)
    {
        await UserAsync(userName);
        await SignInAsync(userName, "Wrong-123");
    }

    [Then(@"^a Warning event ""sign-in failed"" with method local and user name ""(\w+)"" is stored$")]
    public async Task SignInFailed(string userName)
    {
        var entry = await SingleAsync(EventTypes.Authentication.SignInFailed);
        Assert.Equal(EventLevel.Warning, entry.Level);
        Assert.Equal((SignInMethods.Local, userName), (entry.Details[EventDetailKeys.Method], entry.Details[EventDetailKeys.UserName]));
    }

    private void Ldap(string uid)
    {
        driver.Configure("Ldap:Enabled", "true");
        driver.Configure("Ldap:Host", "ldap.example.org");
        driver.Configure("Ldap:BaseDn", "dc=example,dc=org");
        driver.Server.Ldap.Add(uid, "Directory-1", new Dictionary<string, string?> { ["sn"] = "Doe", ["mail"] = $"{uid}@example.org" });
    }

    [When(@"^user ""(\w+)"" signs in through LDAP$")]
    public Task LdapSignIn(string uid)
    {
        Ldap(uid);
        return SignInAsync(uid, "Directory-1");
    }

    [Then(@"^an Information event ""sign-in succeeded"" with method LDAP and actor ""(\w+)"" is stored$")]
    public async Task LdapSucceeded(string actor)
    {
        var entry = await SingleAsync(EventTypes.Authentication.SignInSucceeded);
        Assert.Equal((EventLevel.Information, SignInMethods.Ldap, actor), (entry.Level, entry.Details[EventDetailKeys.Method], entry.ActorName));
    }

    [When(@"^the first LDAP sign-in creates a local account for ""(\w+)""$")]
    public Task LdapCreates(string uid) => LdapSignIn(uid);

    [Then(@"^an Information event ""account created"" with affected user ""(\w+)"" is stored$")]
    public async Task AccountCreated(string userName)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Authentication.AccountCreated && e.SubjectName == userName);
        Assert.Equal((EventLevel.Information, SubjectTypes.User), (entry.Level, entry.SubjectType));
    }

    // --- Roles and opening hours ---

    [When(@"^an administrator removes permission ""([^""]+)"" from role ""(\w+)""$")]
    public async Task RemovesPermission(string permission, string role)
    {
        await driver.CreateRoleAsync(role, [Permissions.ManageOpeningHours, Permissions.BookResources]);
        await driver.SetRolePermissionsAsync(role, [Permissions.BookResources]);
    }

    [Then(@"^an event ""role permissions changed"" with affected role ""(\w+)"" and the removed permission in the details is stored$")]
    public async Task PermissionsChanged(string role)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Roles && e.Details.ContainsKey(EventDetailKeys.RemovedPermissions));
        Assert.Equal((SubjectTypes.Role, role), (entry.SubjectType, entry.SubjectName));
        Assert.Contains(Permissions.ManageOpeningHours, entry.Details[EventDetailKeys.RemovedPermissions]);
    }

    [When(@"^user ""(\w+)"" deletes schedule ""(\w+)""$")]
    public async Task DeletesSchedule(string actor, string name)
    {
        await UserAsync(actor, Permissions.ManageOpeningHours);
        var id = await driver.CreateScheduleAsync(new OpeningHoursSchedule { Name = name });
        Assert.True((await driver.WithAsync<OpeningHoursService, OpeningHoursResult>(s => s.DeleteAsync(driver.Principal(actor), id))).Succeeded);
    }

    [Then(@"^an event ""schedule deleted"" with actor ""(\w+)"" and affected schedule ""(\w+)"" is stored$")]
    public async Task ScheduleDeleted(string actor, string name)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.OpeningHours && e.ActorName == actor);
        Assert.Equal(name, entry.SubjectName);
        Assert.Contains("Deleted", entry.Type, StringComparison.Ordinal);
    }

    // --- Retention ---

    [Given(@"^retention of (\d+) days and an event (\d+) days old$")]
    public async Task Retention(int days, int age)
    {
        driver.Configure("EventLog:RetentionDays", days.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var old in new[] { age, days - 1 })
        {
            await driver.RecordEventAsync(driver.Day(-old, 9), new EventRecord(EventLevel.Information, EventCategory.System, $"Marker{old}"));
        }
    }

    [When(@"^the daily cleanup runs$")]
    public async Task CleanupRuns() =>
        await driver.Server.Services.GetServices<IHostedService>().OfType<EventLogRetentionService>().Single().CleanupAsync();

    [Then(@"^the event is deleted and events (\d+) days old remain$")]
    public async Task OldDeleted(int age) =>
        Assert.Equal([$"Marker{age}"], (await service.EventEntriesAsync()).Where(e => e.Type.StartsWith("Marker", StringComparison.Ordinal)).Select(e => e.Type));

    [When(@"^the application starts with retention 0$")]
    public void StartsWithZero()
    {
        using var app = new SlotterWebFactory(new Dictionary<string, string> { ["EventLog:RetentionDays"] = "0" });
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^startup fails with a configuration error naming the setting$")]
    public void StartupFails()
    {
        Assert.NotNull(_startup);
        Assert.Contains("EventLog:RetentionDays", _startup.ToString());
    }

    // --- Deleted names in details ---

    [Given(@"^a failed sign-in for ""(\w+)""$")]
    public async Task FailedFor(string name)
    {
        await UserAsync(name.ToLowerInvariant());
        await SignInAsync(name, "Wrong-123");
    }

    [Then(@"^the event shows ""deleted user"" as user name$")]
    public async Task UserNameDeleted()
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Details.ContainsKey(EventDetailKeys.UserName) && e.Type != EventTypes.Authentication.AccountDeleted);
        Assert.Equal("", entry.Details[EventDetailKeys.UserName]);
        Assert.Contains(await service.EventLogAsync(), l => l.Contains(DeletedUser, StringComparison.Ordinal));
    }

    [Given(@"^a booking event recorded for ""(\w+)"", whose account is now named ""(\w+)""$")]
    public async Task RenamedBooking(string oldName, string newName)
    {
        await UserAsync(oldName);
        await driver.RecordEventAsync(driver.Day(0, 9), new EventRecord(EventLevel.Information, EventCategory.Bookings, "Marker",
            Details: new Dictionary<string, string> { [EventDetailKeys.UserName] = oldName, [EventDetailKeys.UserId] = driver.User(oldName).Id }));
        var admin = await driver.AdministratorAsync();
        var user = driver.User(oldName);
        var input = new UserInput { UserName = newName, Email = user.Email!, FirstName = user.FirstName, LastName = user.LastName };
        Assert.True((await driver.WithAsync<UserAdminService, UserResult>(s => s.UpdateAsync(admin, user.Id, input))).Succeeded);
        await driver.AddExistingUserAsync(newName);
    }
}
