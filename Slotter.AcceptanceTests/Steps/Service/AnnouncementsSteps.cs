using System.Security.Claims;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Announcements;
using Slotter.Authorization;
using Slotter.EventLog;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Announcements through <see cref="AnnouncementService"/>. "a user" and "an authorized user" are "editor" with "Manage announcements";
/// "the home page" and `/` are what <see cref="AnnouncementService.GetShownAsync"/> returns for the viewer.
/// </summary>
[Binding]
[Scope(Feature = "announcements")]
public sealed class AnnouncementsSteps(SlotterDriver driver, ServiceSteps service)
{
    private const string Editor = "editor";
    private AnnouncementResult? _result;
    private readonly Dictionary<string, List<ShownAnnouncement>> _shown = [];
    private int? _announcement;

    private async Task<ClaimsPrincipal> EditorAsync()
    {
        if (!driver.HasUser(Editor))
        {
            await driver.CreateUserAsync(Editor, [Permissions.ManageAnnouncements], act: false);
        }

        return driver.Principal(Editor);
    }

    private async Task<AnnouncementResult> SaveAsync(Announcement announcement)
    {
        var actor = await EditorAsync();
        _result = await driver.WithAsync<AnnouncementService, AnnouncementResult>(s => s.SaveAsync(actor, announcement));
        _announcement = _result.Id;
        return _result;
    }

    private async Task<int> CreateAsync(Announcement announcement) => (_announcement = await driver.CreateAnnouncementAsync(announcement)).Value;

    /// <summary>Creates <paramref name="announcement"/> on 2027-01-01, before the days the visibility scenarios look at.</summary>
    private async Task CreateEarlyAsync(Announcement announcement) =>
        await driver.Server.AtAsync(new DateTime(2027, 1, 1, 9, 0, 0), () => CreateAsync(announcement));

    private static Announcement New(string title, AnnouncementAudience audience = AnnouncementAudience.Everyone) =>
        new() { Title = title, Text = "Details follow.", Audience = audience };

    private async Task<List<ShownAnnouncement>> ShownAsync(ClaimsPrincipal viewer) =>
        await driver.WithAsync<AnnouncementService, List<ShownAnnouncement>>(s => s.GetShownAsync(viewer));

    private static ClaimsPrincipal Visitor => new(new ClaimsIdentity());

    private void ExpectRejected(AnnouncementIssueCode code, string field)
    {
        Assert.False(_result!.Succeeded, "The announcement was saved.");
        Assert.Contains(_result.Errors, e => e.Code == code && e.Field == field);
    }

    // --- Data ---

    [When(@"^a user saves an announcement without title$")]
    public Task WithoutTitle() => SaveAsync(New(" "));

    [Then(@"^the save is rejected with the message that the title is required$")]
    public void TitleRequired() => ExpectRejected(AnnouncementIssueCode.TitleRequired, AnnouncementFields.Title);

    [When(@"^a user saves an announcement visible from (\d{4}-\d\d-\d\d) until (\d{4}-\d\d-\d\d)$")]
    public Task Backwards(DateOnly from, DateOnly until)
    {
        var announcement = New("Closed on Friday");
        (announcement.VisibleFrom, announcement.VisibleUntil) = (from, until);
        return SaveAsync(announcement);
    }

    [Then(@"^the save is rejected with the message that the last day is before the first day$")]
    public void UntilBeforeFrom() => ExpectRejected(AnnouncementIssueCode.UntilBeforeFrom, AnnouncementFields.VisibleUntil);

    // --- Audience ---

    [Given(@"^an announcement (?:only )?for role ""(\w+)""$")]
    public async Task ForRole(string role)
    {
        var id = await driver.CreateRoleAsync(role, []);
        var announcement = New("Staff meeting", AnnouncementAudience.Roles);
        announcement.Roles = [new AnnouncementRole { RoleId = id }];
        await CreateAsync(announcement);
    }

    [When(@"^""(\w+)"" without ""(\w+)"" and ""(\w+)"" with ""\w+"" open the home page$")]
    public async Task BothOpen(string without, string role, string with)
    {
        await driver.CreateUserAsync(without, [Permissions.BookResources], act: false);
        await driver.CreateUserAsync(with, [Permissions.BookResources], act: false);
        await driver.AddToRoleAsync(with, role);
        foreach (var userName in new[] { without, with })
        {
            _shown[userName] = await ShownAsync(driver.Principal(userName));
        }
    }

    [Then(@"^only ""(\w+)"" sees the announcement$")]
    public void OnlySees(string userName)
    {
        foreach (var (viewer, shown) in _shown)
        {
            Assert.Equal(viewer == userName ? ["Staff meeting"] : [], shown.Select(a => a.Title));
        }
    }

    [Given(@"^announcements ""([^""]+)"" for everyone and ""([^""]+)"" for all signed-in users$")]
    public async Task EveryoneAndSignedIn(string everyone, string signedIn)
    {
        await CreateAsync(New(everyone));
        await CreateAsync(New(signedIn, AnnouncementAudience.SignedIn));
    }

    [When(@"^a visitor who is not signed in opens `/`$")]
    public async Task VisitorOpens() => _shown["visitor"] = await ShownAsync(Visitor);

    [Then(@"^only ""([^""]+)"" is shown$")]
    public void OnlyShown(string title) => Assert.Equal([title], _shown["visitor"].Select(a => a.Title));

    [When(@"^role ""(\w+)"" is deleted$")]
    public async Task RoleDeleted(string role)
    {
        var admin = await driver.AdministratorAsync();
        Assert.True((await driver.WithAsync<RoleService, RoleResult>(s => s.DeleteAsync(admin, driver.RoleId(role)))).Succeeded);
    }

    [Then(@"^the announcement applies to nobody$")]
    public async Task AppliesToNobody()
    {
        var announcement = (await driver.WithAsync<AnnouncementService, Announcement?>(s => s.GetAsync(_announcement!.Value)))!;
        Assert.Equal(AnnouncementAudience.Roles, announcement.Audience);
        Assert.Empty(announcement.Roles);
        await driver.CreateUserAsync("jdoe", [.. Permissions.All], act: false);
        Assert.Empty(await ShownAsync(driver.Principal("jdoe")));
        Assert.Empty(await ShownAsync(Visitor));
    }

    // --- Visibility ---

    [Given(@"^an announcement visible (from|until) (\d{4}-\d\d-\d\d)$")]
    public async Task Visible(string bound, DateOnly day)
    {
        var announcement = New("Closed on Friday");
        if (bound == "from")
        {
            announcement.VisibleFrom = day;
        }
        else
        {
            announcement.VisibleUntil = day;
        }

        await CreateEarlyAsync(announcement);
    }

    [Given(@"^today is (\d{4}-\d\d-\d\d)$")]
    public void Today(DateOnly day) => driver.Server.SetLocal(day.ToDateTime(new TimeOnly(9, 0)));

    [Then(@"^the announcement is shown$")]
    public void Shown() => Assert.Equal(["Closed on Friday"], _shown["visitor"].Select(a => a.Title));

    [Then(@"^the announcement is not shown$")]
    public void NotShown() => Assert.Empty(_shown["visitor"]);

    [Given(@"^a pinned announcement from (\d{4}-\d\d-\d\d) and an unpinned one from (\d{4}-\d\d-\d\d)$")]
    public async Task PinnedAndUnpinned(DateOnly pinnedFrom, DateOnly from)
    {
        var pinned = New("House rules");
        (pinned.Pinned, pinned.VisibleFrom) = (true, pinnedFrom);
        var recent = New("New resin");
        recent.VisibleFrom = from;
        await CreateEarlyAsync(pinned);
        await CreateEarlyAsync(recent);
    }

    [Then(@"^the pinned announcement is shown first, and only the one from (\d{4}-\d\d-\d\d) is marked ""New""$")]
    public void PinnedFirst(DateOnly from)
    {
        var shown = _shown["visitor"];
        Assert.Equal([("House rules", true, false), ("New resin", false, true)], shown.Select(a => (a.Title, a.Pinned, a.IsNew)));
        Assert.Equal(from, shown[1].Since);
    }

    // --- Events ---

    [When(@"^an authorized user creates ""([^""]+)""$")]
    public async Task Creates(string title) => Assert.True((await SaveAsync(New(title))).Succeeded);

    [Then(@"^the event log contains ""Announcement created"" with ""([^""]+)""$")]
    public async Task Logged(string title)
    {
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Category == EventCategory.Announcements && e.Type == EventTypes.Announcements.Created);
        Assert.Equal((Editor, title), (entry.ActorName, entry.SubjectName));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains(title) && e.Contains(Editor));
    }
}
