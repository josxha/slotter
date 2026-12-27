using System.Globalization;
using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Components.Pages.Events;
using Slotter.Events;

namespace Slotter.Tests.Components;

/// <summary>The "Manage" tab of the events page: filters, cancel and delete (events).</summary>
public sealed class EventManageListTests : PageTestContext
{
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        UseOnRendererSide<EventActions>();
        await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter");
    }

    private async Task<int> EventAsync(string name, DateTime start, DateTime end)
    {
        var input = new EventInput(name, null, start, end, null, 10m, User.UserId(), [new EventResourceInput(_laser, EventResourceMode.Use, null)]);
        var result = await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private static IEnumerable<string> Rows(IRenderedComponent<EventManageList> page) => page.FindAll("tbody tr").Select(r => r.TextContent);

    [Fact]
    public async Task Filters_cancel_and_delete()
    {
        Clock.SetLocal(Monday.AddDays(-7));
        await EventAsync("Old course", Monday.AddDays(-7).AddHours(13), Monday.AddDays(-7).AddHours(14));
        Clock.SetLocal(Monday.AddHours(9));
        await EventAsync("Running course", Monday.AddHours(12), Monday.AddHours(14));
        var cancelled = await EventAsync("Cancelled course", Monday.AddDays(2).AddHours(13), Monday.AddDays(2).AddHours(14));
        var summary = await WithAsync<EventService, EventSummary?>(s => s.GetAsync(User, cancelled));
        Assert.True((await WithAsync<EventService, EventResult>(s => s.CancelAsync(User, cancelled, summary!.ChangedAt, "Teacher ill"))).Succeeded);
        await EventAsync("New course", Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14));
        Clock.SetLocal(Monday.AddHours(12).AddMinutes(30));

        var page = RenderPage<EventManageList>();
        page.WaitForElement("tbody tr");
        Assert.Equal(Monday.ToString("d", CultureInfo.CurrentCulture), Field(page, "From").GetAttribute("value"));
        Assert.True(string.IsNullOrEmpty(Field(page, "To").GetAttribute("value")));
        Assert.Equal(2, Rows(page).Count());
        Assert.Contains(Rows(page), r => r.Contains("Running course") && r.Contains("Running"));

        var showCancelled = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("Show cancelled")).QuerySelector("input")!;
        await page.InvokeAsync(() => showCancelled.ChangeAsync(new() { Value = true }));
        page.WaitForAssertion(() => Assert.Contains(Rows(page), r => r.Contains("Cancelled course") && r.Contains("Teacher ill")));

        var cancel = page.InvokeAsync(() => page.FindAll("tbody tr").Single(r => r.TextContent.Contains("New course"))
            .QuerySelector("button[aria-label='Cancel event']")!.ClickAsync(new()));
        Dialogs!.WaitForElement("textarea");
        await FillAsync(Dialogs!, "Reason for cancellation", "Room needed");
        await ClickAsync(Dialogs!, "Cancel event");
        await cancel;
        page.WaitForAssertion(() => Assert.Contains(Rows(page), r => r.Contains("New course") && r.Contains("Room needed")));

        await FillAsync(page, "To", Monday.AddDays(1).ToString("d", CultureInfo.CurrentCulture));
        page.WaitForAssertion(() => Assert.Equal(2, Rows(page).Count()));
        Assert.DoesNotContain(Rows(page), r => r.Contains("Cancelled course"));

        await FillAsync(page, "From", "");
        await FillAsync(page, "To", Monday.AddDays(-1).ToString("d", CultureInfo.CurrentCulture));
        page.WaitForAssertion(() => Assert.Contains("Old course", Assert.Single(Rows(page))));
        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.Empty(page.FindAll("tbody tr")));
        Assert.False(await DbAsync(db => db.Events.AnyAsync(e => e.Name == "Old course")));
    }
}
