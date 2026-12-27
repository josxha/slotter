using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Data;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Components;

/// <summary>Feedback form and "Complete" dialog on the booking page (booking-completion). "desk" holds "Complete bookings".</summary>
public sealed class BookingCompletionPageTests : PageTestContext
{
    private ApplicationUser _jdoe = default!;
    private ApplicationUser _desk = default!;
    private int _booking;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        var camera = await ResourceAsync("Camera", r => r.FieldAssignments = TestFields.Assign(
        [
            new() { Label = "Feedback", Type = BookingAttributeType.Text, Required = true, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.User },
            new() { Label = "Condition", Type = BookingAttributeType.Text, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.Both },
            new() { Label = "Parts returned", Type = BookingAttributeType.Checklist, Choices = ["Body", "Lens", "Charger"], Phase = BookingFieldPhase.Feedback,
                FilledBy = BookingFieldFilledBy.Staff },
            new() { Label = "Defects", Type = BookingAttributeType.Text, Required = true, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.Staff },
        ]));
        _jdoe = await App.CreateUserAsync("jdoe", Permissions.BookResources);
        _desk = await App.CreateUserAsync("desk", Permissions.CompleteBookings);
        _booking = await BookAsync(_jdoe, camera, Monday.AddHours(13), Monday.AddHours(14));
        Clock.SetLocal(Monday.AddHours(15));
    }

    private IRenderedComponent<BookingDetailsPage> Render()
    {
        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, _booking));
        page.WaitForElement("table");
        return page;
    }

    private async Task<Dictionary<string, string?>> ValuesAsync(params (string Label, string Value)[] values)
    {
        var fields = await DbAsync(db => db.BookingFields.ToDictionaryAsync(f => f.Label, f => f.Id));
        return values.ToDictionary(v => "field:" + fields[v.Label], v => (string?)v.Value);
    }

    private async Task<BookingResult> CompleteAsync()
    {
        var values = await ValuesAsync(("Defects", "None"));
        return await WithAsync<BookingService, BookingResult>(s => s.CompleteAsync(AccessControlFixture.Principal(_desk), _booking, values));
    }

    /// <summary>Checks the check box <paramref name="text"/>; MudBlazor check boxes react to change, not click.</summary>
    private static Task CheckAsync<TComponent>(IRenderedComponent<TComponent> cut, string text) where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        cut.InvokeAsync(() => cut.FindAll("label").Single(l => l.QuerySelector("input[type='checkbox']") is not null && l.TextContent.Trim() == text)
            .QuerySelector("input")!.ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true }));

    private static List<string> Rows(IRenderedComponent<BookingDetailsPage> page) =>
        page.FindAll("[data-testid='feedback-value']").Select(r => r.TextContent.Trim()).ToList();

    [Fact]
    public async Task User_saves_feedback_in_the_form_after_the_required_field_is_filled()
    {
        await ActAsAsync(_jdoe);
        var page = Render();
        Assert.Empty(page.FindAll("[data-testid='complete']"));
        Assert.Equal(["Feedback", "Condition"], page.Find("[data-testid='feedback-form']").QuerySelectorAll("label").Select(l => l.TextContent.Trim().TrimEnd('*').Trim()));

        await ClickAsync(page, "Save feedback");
        page.WaitForAssertion(() => Assert.Contains("This field is required.", page.Find("[data-testid='feedback-form']").TextContent));

        await FillAsync(page, "Feedback", "Fine");
        await FillAsync(page, "Condition", "Lens was dirty");
        await ClickAsync(page, "Save feedback");

        Assert.Contains("Feedback saved.", StatusMessages());
        page.WaitForAssertion(() => Assert.Equal(2, Rows(page).Count));
        Assert.Contains("Fine", Rows(page)[0]);
        Assert.Contains("jdoe", Rows(page)[1]);
        Assert.Contains("Lens was dirty", Rows(page)[1]);

        // Completed meanwhile: the form reports it.
        Assert.True((await CompleteAsync()).Succeeded);
        await ClickAsync(page, "Save feedback");
        Assert.Contains("The booking is already completed.", StatusMessages());
    }

    [Fact]
    public async Task Staff_complete_in_the_dialog_with_the_user_feedback_shown()
    {
        var feedback = await ValuesAsync(("Feedback", "Fine"), ("Condition", "Lens was dirty"));
        Assert.True((await WithAsync<BookingService, BookingResult>(s => s.GiveFeedbackAsync(AccessControlFixture.Principal(_jdoe), _booking, feedback))).Succeeded);
        await ActAsAsync(_desk);
        var page = Render();
        Assert.Empty(page.FindAll("[data-testid='feedback-form']"));

        var open = ClickAsync(page, "Complete");
        var dialogs = Dialogs!;
        dialogs.WaitForElement("[data-testid='complete-dialog']");
        Assert.Contains("Lens was dirty", dialogs.Find("[data-testid='complete-dialog']").TextContent);

        await ClickAsync(dialogs, "Complete");
        dialogs.WaitForAssertion(() => Assert.Contains("This field is required.", dialogs.Markup));
        Assert.False(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == _booking && b.CompletedAt != null)));

        await FillAsync(dialogs, "Defects", "Scratch on lens");
        await FillAsync(dialogs, "Condition", "Lens cleaned");
        await CheckAsync(dialogs, "Body");
        await CheckAsync(dialogs, "Lens");
        await ClickAsync(dialogs, "Complete");
        await open;

        Assert.Contains("Booking completed.", StatusMessages());
        page.WaitForElement("[data-testid='completed-info']");
        Assert.Contains("desk", page.Find("[data-testid='completed-info']").TextContent);
        var rows = Rows(page);
        Assert.Equal(4, rows.Count);
        Assert.Contains("Lens cleaned", rows[1]);
        Assert.Contains("Body, Lens", rows[2]);
        Assert.Contains("Missing: Charger", rows[2]);
        Assert.Contains("Scratch on lens", rows[3]);
        Assert.Empty(page.FindAll("[data-testid='complete']"));
    }

    [Fact]
    public async Task Shared_answer_is_optional_for_the_user_and_prefilled_for_staff()
    {
        var laser = await ResourceAsync("Laser cutter", r => r.FieldAssignments = TestFields.Assign(
        [
            new() { Name = "Condition (laser)", Label = "Condition", Type = BookingAttributeType.Text, Required = true, Phase = BookingFieldPhase.Feedback, FilledBy = BookingFieldFilledBy.Either },
        ]));
        Clock.SetLocal(Monday.AddHours(9));
        _booking = await BookAsync(_jdoe, laser, Monday.AddHours(13), Monday.AddHours(14));
        Clock.SetLocal(Monday.AddHours(15));

        await ActAsAsync(_jdoe);
        var page = Render();
        var form = page.Find("[data-testid='feedback-form']");
        Assert.Equal(["Condition"], form.QuerySelectorAll("label").Select(l => l.TextContent.Trim()));
        await ClickAsync(page, "Save feedback");
        Assert.DoesNotContain("This field is required.", page.Find("[data-testid='feedback-form']").TextContent);
        await FillAsync(page, "Condition", "Lens was dirty");
        await ClickAsync(page, "Save feedback");
        page.WaitForAssertion(() => Assert.Single(Rows(page)));

        await ActAsAsync(_desk);
        page = Render();
        var open = ClickAsync(page, "Complete");
        var dialogs = Dialogs!;
        dialogs.WaitForElement("[data-testid='complete-dialog']");
        Assert.Equal("Lens was dirty", dialogs.Find("[data-testid='complete-dialog'] input").GetAttribute("value"));
        // Shown once, as the prefilled input, not again in the user's feedback.
        Assert.Empty(dialogs.FindAll("[data-testid='complete-dialog'] strong"));
        await ClickAsync(dialogs, "Complete");
        await open;

        page.WaitForElement("[data-testid='completed-info']");
        var row = Assert.Single(Rows(page));
        Assert.Contains("jdoe", row);
        Assert.Contains("Lens was dirty", row);
    }

    [Fact]
    public async Task Dialog_reports_a_completion_meanwhile_and_closes_on_cancel()
    {
        await ActAsAsync(_desk);
        var page = Render();
        var open = ClickAsync(page, "Complete");
        var dialogs = Dialogs!;
        dialogs.WaitForElement("[data-testid='complete-dialog']");

        Assert.True((await CompleteAsync()).Succeeded);
        await FillAsync(dialogs, "Defects", "None");
        await ClickAsync(dialogs, "Complete");
        dialogs.WaitForAssertion(() => Assert.Contains("The booking is already completed.", dialogs.Markup));

        await ClickAsync(dialogs, "Cancel");
        await open;
        Assert.DoesNotContain("Booking completed.", StatusMessages());
    }
}
