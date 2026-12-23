using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Components.Pages.Bookables;
using Slotter.Components.Pages.OpeningHours;
using Slotter.Components.Pages.Roles;
using Slotter.OpeningHours;
using Slotter.Tests.OpeningHours;

namespace Slotter.Tests.Components;

/// <summary>Deleting from the management lists: results show in the page area (app-layout "Status messages").</summary>
public sealed class ListDeleteTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
    }

    [Fact]
    public async Task Deleted_resource_is_reported()
    {
        await ResourceAsync("Laser cutter");
        var page = RenderPage<ResourceList>();

        await DeleteAsync(page, "Laser cutter");

        Assert.Equal(["\"Laser cutter\" deleted."], StatusMessages());
        Assert.False(await DbAsync(db => db.Resources.AnyAsync()));
    }

    [Fact]
    public async Task Group_with_resources_is_not_deleted_and_the_reason_is_shown()
    {
        var group = await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, new ResourceGroup { Name = "3D printing" }));
        await ResourceAsync("Prusa MK4", r => r.GroupId = group.Id);
        var page = RenderPage<ResourceGroupList>();

        await DeleteAsync(page, "3D printing");

        Assert.NotEmpty(StatusMessages());
        Assert.DoesNotContain("\"3D printing\" deleted.", StatusMessages());
        Assert.True(await DbAsync(db => db.ResourceGroups.AnyAsync()));
    }

    [Fact]
    public async Task Deleted_role_is_reported()
    {
        var role = await WithAsync<RoleService, RoleResult>(s => s.SaveAsync(User, null, "Lab staff", [Permissions.BookResources]));
        Assert.True(role.Succeeded);
        var page = RenderPage<RoleList>();

        await DeleteAsync(page, "Lab staff");

        Assert.Equal(["Role \"Lab staff\" deleted."], StatusMessages());
    }

    [Fact]
    public async Task Schedule_used_as_parent_is_not_deleted_until_its_child_is_gone()
    {
        var parent = await ScheduleAsync(new OpeningHoursSchedule { Name = "Lab" });
        await ScheduleAsync(new OpeningHoursSchedule { Name = "Lab winter", ParentScheduleId = parent });
        var page = RenderPage<OpeningHoursList>();

        await DeleteAsync(page, "Lab");
        Assert.NotEmpty(StatusMessages());
        Assert.DoesNotContain("\"Lab\" deleted.", StatusMessages());

        await DeleteAsync(page, "Lab winter");
        Assert.Equal(["\"Lab winter\" deleted."], StatusMessages());
        Assert.Equal(["Lab"], await DbAsync(db => db.OpeningHoursSchedules.Select(s => s.Name).ToListAsync()));
    }

    private async Task<int> ScheduleAsync(OpeningHoursSchedule schedule)
    {
        var result = await WithAsync<OpeningHoursService, OpeningHoursResult>(s =>
            s.SaveAsync(User, schedule.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:00", "18:00")));
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    /// <summary>Clicks the delete button of the row whose first cell is <paramref name="name"/> and confirms the dialog.</summary>
    private async Task DeleteAsync<TPage>(IRenderedComponent<TPage> page, string name) where TPage : IComponent
    {
        AngleSharp.Dom.IElement Row() => page.FindAll("tbody tr").Single(r => r.QuerySelector("td")!.TextContent.Trim() == name);
        page.WaitForAssertion(() => Row());

        var delete = page.InvokeAsync(() => Row().QuerySelector("button[aria-label='Delete']")!.ClickAsync(new()));
        await AnswerDialogAsync("Delete");
        await delete;
    }
}
