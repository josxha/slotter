using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Announcements;
using Slotter.EventLog;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Announcements;

public sealed class AnnouncementServiceTests : BookingTestBase
{
    private static readonly ClaimsPrincipal Visitor = new(new ClaimsIdentity());

    private readonly AnnouncementService _service;

    public AnnouncementServiceTests()
    {
        _service = Scope.ServiceProvider.GetRequiredService<AnnouncementService>();
        F.Time.SetLocal(new DateTime(2027, 3, 10, 9, 0, 0));
    }

    private async Task<int> SaveAsync(string title, AnnouncementAudience audience, params string[] roles)
    {
        var result = await _service.SaveAsync(Admin, new Announcement
        {
            Title = title,
            Text = "Line 1\nLine 2",
            Audience = audience,
            Roles = roles.Select(r => new AnnouncementRole { RoleId = r }).ToList(),
        });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
        return result.Id!.Value;
    }

    private async Task<List<string>> ShownAsync(ClaimsPrincipal viewer) => (await _service.GetShownAsync(viewer)).Select(a => a.Title).ToList();

    [Fact]
    public async Task Audience_decides_who_sees_an_announcement()
    {
        await InitAsync();
        await SaveAsync("Closed on Friday", AnnouncementAudience.Everyone);
        await SaveAsync("New resin", AnnouncementAudience.SignedIn);
        await SaveAsync("Staff meeting", AnnouncementAudience.Roles, StaffRole);
        await SaveAsync("Welcome", AnnouncementAudience.Roles, Slotter.Authorization.BuiltInRoles.SignedInUsersId);

        Assert.Equal(["Closed on Friday"], await ShownAsync(Visitor));
        Assert.Equal(["Closed on Friday", "New resin", "Welcome"], (await ShownAsync(P(Jdoe))).Order());
        Assert.Equal(["Closed on Friday", "New resin", "Staff meeting", "Welcome"], (await ShownAsync(P(Assistant))).Order());
        var shown = (await _service.GetShownAsync(P(Assistant))).First(a => a.Title == "Staff meeting");
        Assert.Equal(("Line 1\nLine 2", new DateOnly(2027, 3, 10), true), (shown.Text, shown.Since, shown.IsNew));
    }

    [Fact]
    public async Task Deleting_the_last_role_hides_the_announcement()
    {
        await InitAsync();
        await SaveAsync("Staff meeting", AnnouncementAudience.Roles, StaffRole);

        Assert.True((await F.Roles(Scope).DeleteAsync(Admin, StaffRole)).Succeeded);

        Assert.Empty(await ShownAsync(P(Assistant)));
        Assert.Empty(await ShownAsync(P(Jdoe)));
        var stored = Assert.Single(await _service.GetAllAsync());
        Assert.Equal((AnnouncementAudience.Roles, 0), (stored.Audience, stored.Roles.Count));
    }

    [Fact]
    public async Task Visibility_period_and_changes()
    {
        await InitAsync();
        var id = await SaveAsync("Closed on Friday", AnnouncementAudience.Everyone);
        var a = (await _service.GetAsync(id))!;
        a.VisibleFrom = new DateOnly(2027, 3, 11);
        Assert.True((await _service.SaveAsync(Admin, a)).Succeeded);

        Assert.Empty(await ShownAsync(Visitor));
        F.Time.SetLocal(new DateTime(2027, 3, 11, 0, 0, 0));
        Assert.Equal(["Closed on Friday"], await ShownAsync(Visitor));
    }

    [Fact]
    public async Task Only_holders_of_manage_announcements_change_them_and_changes_are_logged()
    {
        await InitAsync();
        var denied = await _service.SaveAsync(P(Assistant), new Announcement { Title = "x", Text = "y" });
        Assert.Equal(AnnouncementIssueCode.NotAllowed, Assert.Single(denied.Errors).Code);

        var id = await SaveAsync("Closed on Friday", AnnouncementAudience.Everyone);
        Assert.Equal(AnnouncementIssueCode.NotAllowed, Assert.Single((await _service.DeleteAsync(P(Assistant), id)).Errors).Code);
        Assert.True((await _service.DeleteAsync(Admin, id)).Succeeded);
        Assert.Empty(await _service.GetAllAsync());

        var logged = (await F.EventsAsync()).Where(e => e.Category == EventCategory.Announcements).Select(e => (e.Type, e.SubjectName));
        Assert.Equal([(EventTypes.Announcements.Created, "Closed on Friday"), (EventTypes.Announcements.Deleted, "Closed on Friday")],
            logged.OrderBy(e => e.Type == EventTypes.Announcements.Deleted));
    }

    [Fact]
    public async Task Saving_for_a_role_deleted_meanwhile_is_rejected()
    {
        await InitAsync();
        Assert.True((await F.Roles(Scope).DeleteAsync(Admin, StaffRole)).Succeeded);

        var result = await _service.SaveAsync(Admin, new Announcement
        {
            Title = "Staff meeting", Text = "Room 2", Audience = AnnouncementAudience.Roles, Roles = [new AnnouncementRole { RoleId = StaffRole }],
        });

        Assert.Equal((AnnouncementIssueCode.RolesRequired, AnnouncementFields.Roles), (Assert.Single(result.Errors).Code, result.Errors[0].Field));
        Assert.Empty(await _service.GetAllAsync());
    }
}
