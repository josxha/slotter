using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Components.Pages.OpeningHours;
using Slotter.OpeningHours;
using Slotter.Tests.OpeningHours;

namespace Slotter.Tests.Components;

/// <summary>The opening hours form: weekly hours and exceptions (opening-hours).</summary>
public sealed class OpeningHoursEditPageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
    }

    private async Task<int> LabAsync()
    {
        var schedule = new OpeningHoursSchedule { Name = "Lab" }.OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:00", "18:00")
            .Closed("Holiday", new DateOnly(2027, 1, 6));
        var result = await WithAsync<OpeningHoursService, OpeningHoursResult>(s => s.SaveAsync(User, schedule));
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private Task<OpeningHoursSchedule> LoadAsync(int id) =>
        DbAsync(db => db.OpeningHoursSchedules.Include(s => s.Exceptions).AsNoTracking().SingleAsync(s => s.Id == id));

    private IRenderedComponent<OpeningHoursEdit> Render(int? id = null)
    {
        var page = RenderPage<OpeningHoursEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    [Fact]
    public async Task Edit_an_exception_and_save()
    {
        var id = await LabAsync();
        var page = Render(id);

        var edit = ClickAsync(page, "Edit");
        Dialogs!.WaitForElement("input");
        await FillAsync(Dialogs!, "Reason", "Epiphany");
        await AnswerDialogAsync("Apply");
        await edit;
        page.WaitForAssertion(() => Assert.Contains("Epiphany", page.Markup));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/opening-hours", Navigation.Uri));
        Assert.Contains("Schedule saved.", StatusMessages());
        Assert.Equal("Epiphany", Assert.Single((await LoadAsync(id)).Exceptions).Reason);
    }

    [Fact]
    public async Task Exception_dialog_requires_a_reason_and_can_be_cancelled()
    {
        var page = Render();

        var add = ClickAsync(page, "Add exception");
        await AnswerDialogAsync("Apply");
        Dialogs!.WaitForAssertion(() => Assert.NotEmpty(Dialogs!.FindAll(".mud-input-error")));
        await AnswerDialogAsync("Cancel");
        await add;

        Assert.Contains("No exceptions.", page.Markup);
    }

    [Fact]
    public async Task Removed_exception_is_deleted_on_save()
    {
        var id = await LabAsync();
        var page = Render(id);

        await ClickAsync(page, "Delete");
        Assert.Contains("No exceptions.", page.Markup);
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/opening-hours", Navigation.Uri));
        Assert.Empty((await LoadAsync(id)).Exceptions);
    }

    [Fact]
    public async Task Open_day_without_times_is_reported()
    {
        var page = Render();
        await FillAsync(page, "Name", "Workshop");
        var monday = page.FindAll("label.mud-switch").First(l => l.TextContent.Contains("Monday")).QuerySelector("input")!;
        await page.InvokeAsync(() => monday.ChangeAsync(new() { Value = true }));

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.False(await DbAsync(db => db.OpeningHoursSchedules.AnyAsync()));
    }

    [Fact]
    public void Unknown_schedule_shows_not_found()
    {
        var page = RenderPage<OpeningHoursEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Schedule not found.", page.Markup));
    }
}
