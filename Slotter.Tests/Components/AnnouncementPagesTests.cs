using Bunit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Announcements;
using Slotter.Authorization;
using Slotter.Components.Pages.Announcements;

namespace Slotter.Tests.Components;

/// <summary>Announcement list and form (announcements).</summary>
public sealed class AnnouncementPagesTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
    }

    private async Task<int> AnnouncementAsync(string title, DateOnly? from = null, DateOnly? until = null, bool pinned = false,
        AnnouncementAudience audience = AnnouncementAudience.SignedIn, params string[] roleIds)
    {
        var result = await WithAsync<AnnouncementService, AnnouncementResult>(s => s.SaveAsync(User, new Announcement
        {
            Title = title, Text = "Text", VisibleFrom = from, VisibleUntil = until, Pinned = pinned, Audience = audience,
            Roles = roleIds.Select(id => new AnnouncementRole { RoleId = id }).ToList(),
        }));
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private Task<List<Announcement>> AllAsync() => DbAsync(db => db.Announcements.Include(a => a.Roles).AsNoTracking().ToListAsync());

    private IRenderedComponent<AnnouncementEdit> RenderEdit(int? id = null)
    {
        var page = RenderPage<AnnouncementEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    [Fact]
    public async Task New_announcement_for_selected_roles()
    {
        var role = new IdentityRole("Staff");
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(role));
        var page = RenderEdit();
        await FillAsync(page, "Title", "Closed on Friday");
        await FillAsync(page, "Text", "The lab is closed.");
        await page.InvokeAsync(() => page.FindAll("input[type='radio']")[2].ClickAsync(new()));
        page.WaitForElement("[role='combobox'][aria-label='Roles']");
        await SelectAsync(page, "Roles", "Staff");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/announcements", Navigation.Uri));
        Assert.Contains("Announcement saved.", Snackbars());
        var saved = Assert.Single(await AllAsync());
        Assert.Equal(AnnouncementAudience.Roles, saved.Audience);
        Assert.Equal(role.Id, Assert.Single(saved.Roles).RoleId);
    }

    [Fact]
    public async Task Missing_title_is_marked()
    {
        var page = RenderEdit();

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", Snackbars()));
        Assert.Empty(await AllAsync());
    }

    [Fact]
    public async Task Edit_and_copy_keep_the_dates()
    {
        var id = await AnnouncementAsync("Holidays", new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28));
        var page = RenderEdit(id);
        await FillAsync(page, "Title", "Winter holidays");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.EndsWith("/announcements", Navigation.Uri));

        Navigation.NavigateTo($"announcements/new?copy={id}");
        var copy = RenderEdit();
        Assert.Equal("Winter holidays (copy)", Field(copy, "Title").GetAttribute("value"));
        await ClickAsync(copy, "Save");

        await EventuallyAsync(async () => (await AllAsync()).Count == 2);
        Assert.All(await AllAsync(), a => Assert.Equal(new DateOnly(2027, 2, 28), a.VisibleUntil));
    }

    [Fact]
    public void Unknown_announcement_shows_not_found()
    {
        var page = RenderPage<AnnouncementEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("The announcement does not exist (anymore).", page.Markup));
    }

    [Fact]
    public async Task List_marks_expired_upcoming_and_pinned_and_deletes()
    {
        var role = new IdentityRole("Staff");
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(role));
        await AnnouncementAsync("Old", until: new DateOnly(2026, 12, 31));
        await AnnouncementAsync("Soon", from: new DateOnly(2027, 2, 1));
        await AnnouncementAsync("Pinned", pinned: true, audience: AnnouncementAudience.Roles, roleIds: role.Id);
        var page = RenderPage<AnnouncementList>();
        page.WaitForElement("tbody tr");

        var rows = page.FindAll("tbody tr");
        Assert.Contains("Expired", rows.Single(r => r.TextContent.Contains("Old")).TextContent);
        Assert.Contains("Not yet visible", rows.Single(r => r.TextContent.Contains("Soon")).TextContent);
        Assert.Contains("Staff", rows.Single(r => r.TextContent.Contains("Pinned")).TextContent);

        var delete = page.InvokeAsync(() => page.FindAll("tbody tr").Single(r => r.TextContent.Contains("Old"))
            .QuerySelector("button[aria-label='Delete']")!.ClickAsync(new()));
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        Assert.Contains("\"Old\" deleted.", Snackbars());
    }
}
