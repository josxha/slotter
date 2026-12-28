using Slotter.Time;
using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Events;
using Slotter.Data;
using Slotter.Events;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Components;

/// <summary>The event page: own registration with questions, participant list for managers, cancel and delete (event-registration-ui, events).</summary>
public sealed class EventPageTests : PageTestContext
{
    private ApplicationUser _admin = default!;
    private ApplicationUser _ben = default!;
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        UseOnRendererSide<EventActions>();
        _admin = await SignInAsync("admin", [.. Permissions.All]);
        _ben = await App.CreateUserAsync("ben", Permissions.BookResources);
        _laser = await ResourceAsync("Laser cutter");
    }

    private async Task<int> EventAsync(int? places = 8, decimal? fee = null, bool question = false, DateTime? start = null)
    {
        var from = start ?? Monday.AddDays(1).AddHours(13);
        EventQuestionInput[] questions = question ? [new("Material", BookingAttributeType.Text, true, 50, [], null)] : [];
        var input = new EventInput("Laser introduction", "About lasers", from, from.AddHours(2), places, fee, _admin.Id,
            [new EventResourceInput(_laser, EventResourceMode.Use, null)], new EventRegistrationInput(true, Questions: questions));
        var result = await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private async Task RegisterAsync(ApplicationUser user, int id)
    {
        var result = await WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.RegisterAsync(AccessControlFixture.Principal(user), id, new Dictionary<string, string?>(), true));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    private Task<List<EventRegistration>> RegistrationsAsync() => DbAsync(db => db.EventRegistrations.AsNoTracking().ToListAsync());

    private IRenderedComponent<EventPage> Render(int id)
    {
        var page = RenderPage<EventPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='registration']");
        return page;
    }

    [Fact]
    public async Task Back_returns_to_the_calendar_it_was_opened_from()
    {
        var id = await EventAsync();
        Assert.Equal("events", Render(id).Find("a[aria-label='Back']").GetAttribute("href"));

        Navigation.NavigateTo($"events/{id}?returnUrl=calendar%3Fview%3Dweek");
        var page = Render(id);

        Assert.Equal("calendar?view=week", page.Find("a[aria-label='Back']").GetAttribute("href"));
        Assert.Equal($"events/{id}/edit?returnUrl=calendar%3Fview%3Dweek", page.Find("[data-testid='edit']").GetAttribute("href"));
    }

    [Fact]
    public async Task Participant_answers_the_question_registers_and_cancels()
    {
        var id = await EventAsync(fee: 15m, question: true);
        await ActAsAsync(_ben);
        var page = Render(id);

        await ClickAsync(page, "Register");
        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        await FillAsync(page, "Material", "Wood");
        await ClickAsync(page, "Register");

        page.WaitForAssertion(() => Assert.NotNull(page.Find("[data-testid='registered']")));
        Assert.Contains("You are registered.", StatusMessages());
        Assert.Contains("Wood", page.Markup);

        var cancel = ClickAsync(page, "Cancel registration");
        await AnswerDialogAsync("Cancel registration");
        await cancel;

        page.WaitForAssertion(() => Assert.Contains("Your registration is cancelled.", page.Markup));
        Assert.Equal(EventRegistrationStatus.Cancelled, Assert.Single(await RegistrationsAsync()).Status);
    }

    [Fact]
    public async Task Full_event_offers_the_waiting_list_to_join_and_leave()
    {
        var id = await EventAsync(places: 1);
        await RegisterAsync(_admin, id);
        await ActAsAsync(_ben);
        var page = Render(id);

        Assert.Contains("No places left.", page.Find("[data-testid='register-problem']").TextContent);
        Assert.Empty(page.FindAll("[data-testid='register']"));
        Assert.Equal("0 on the waiting list", page.Find("[data-testid='waiting-count']").TextContent);
        await ClickAsync(page, "Notify me when a place becomes free");

        page.WaitForAssertion(() => Assert.Equal("You will be notified when a place becomes free.", page.Find("[data-testid='waiting']").TextContent.Trim()));
        Assert.DoesNotContain("You will be notified", StatusMessages());
        Assert.Equal("1 on the waiting list", page.Find("[data-testid='waiting-count']").TextContent);

        await ClickAsync(page, "Stop notifications");

        page.WaitForAssertion(() => Assert.Contains("Your waiting-list entry ended.", page.Find("[data-testid='waiting-ended']").TextContent));
        Assert.Contains("You will no longer be notified.", StatusMessages());
        Assert.NotNull(page.Find("[data-testid='join-waiting-list']"));
        Assert.Equal(EventRegistrationStatus.WaitingEnded, (await RegistrationsAsync()).Single(r => r.UserId == _ben.Id).Status);
    }

    [Fact]
    public async Task Manager_sees_and_removes_waiting_list_entries()
    {
        var id = await EventAsync(places: 1);
        await RegisterAsync(_admin, id);
        var joined = await WithAsync<EventRegistrationService, RegistrationResult>(s =>
            s.JoinWaitingListAsync(AccessControlFixture.Principal(_ben), id));
        Assert.True(joined.Succeeded);
        var page = Render(id);
        page.WaitForAssertion(() => Assert.Contains("ben", page.Find("[data-testid='waiting-list']").TextContent));
        Assert.Contains("Waiting list (1)", page.Find("[data-testid='waiting-list']").TextContent);
        Assert.DoesNotContain("ben", page.Find("[data-testid='participants']").TextContent);

        var remove = page.InvokeAsync(() => page.Find("button[data-testid='remove-waiting']").ClickAsync(new()));
        Dialogs!.WaitForAssertion(() => Assert.Contains("from the waiting list", Dialogs.Markup));
        await AnswerDialogAsync("Remove from waiting list");
        await remove;

        page.WaitForAssertion(() => Assert.Contains("Nobody is on the waiting list.", page.Find("[data-testid='waiting-list']").TextContent));
        Assert.Contains("Removed from the waiting list.", StatusMessages());
    }

    [Fact]
    public async Task Registration_awaiting_payment_shows_the_deadline_and_expires()
    {
        var id = await EventAsync(fee: 15m, start: Monday.AddDays(3).AddHours(13));
        await RegisterAsync(_ben, id);
        var page = Render(id);
        page.WaitForAssertion(() => Assert.Contains("ben", page.Find("[data-testid='participants']").TextContent));
        Assert.StartsWith("Awaiting payment until", page.Find("[data-testid='participant-payment'] [data-testid='payment-due']").TextContent.Trim());

        await ActAsAsync(_ben);
        page = Render(id);
        Assert.Matches(@"^Awaiting payment until .+, €15\.00 open\. Pay it before the deadline;",
            System.Text.RegularExpressions.Regex.Replace(page.Find("[data-testid='awaiting-payment']").TextContent, @"\s+", " ").Trim());

        Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(1, await WithAsync<EventRegistrationService, int>(s => s.ExpireUnpaidAsync()));
        page = Render(id);
        Assert.Contains("not paid in time", page.Find("[data-testid='registration-cancelled']").TextContent);
    }

    [Fact]
    public async Task Manager_marks_paid_and_removes_a_participant()
    {
        var id = await EventAsync(fee: 15m);
        await RegisterAsync(_ben, id);
        var page = Render(id);
        page.WaitForAssertion(() => Assert.Contains("ben", page.Find("[data-testid='participants']").TextContent));

        var paid = page.InvokeAsync(() => page.Find("input[data-testid='paid']").ChangeAsync(new() { Value = true }));
        Dialogs!.WaitForElement("[data-testid='payment-details']");
        await FillAsync(Dialogs, "Payment details", "Card 7731");
        await AnswerDialogAsync("Mark as paid");
        await paid;
        await EventuallyAsync(() => DbAsync(db => db.Payments.AnyAsync(p => p.EventRegistrationId != null && p.Status == Slotter.Payments.PaymentStatus.Paid
            && p.Details == "Card 7731")));

        var remove = page.InvokeAsync(() => page.Find("button[data-testid='remove']").ClickAsync(new()));
        Dialogs!.WaitForAssertion(() => Assert.NotNull(Dialogs.Find("[data-testid='remove-reason'] textarea, textarea[data-testid='remove-reason']")));
        await Dialogs.InvokeAsync(() => Dialogs.Find("[data-testid='remove-reason'] textarea, textarea[data-testid='remove-reason']").ChangeAsync(new() { Value = "Did not show up" }));
        await AnswerDialogAsync("Remove participant");
        await remove;

        page.WaitForAssertion(() => Assert.Contains("No participants yet.", page.Markup));
        Assert.Contains("Participant removed.", StatusMessages());
        var showCancelled = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("Show cancelled")).QuerySelector("input")!;
        await page.InvokeAsync(() => showCancelled.ChangeAsync(new() { Value = true }));
        page.WaitForAssertion(() => Assert.Contains("Cancelled", page.Find("[data-testid='participants']").TextContent));
        Assert.Contains("Did not show up", page.Find("[data-testid='participants']").TextContent);
    }

    [Fact]
    public async Task Cancelled_participant_without_reason_or_email_shows_only_the_status()
    {
        var id = await EventAsync();
        await RegisterAsync(_ben, id);
        await DbAsync(db => db.Users.Where(u => u.Id == _ben.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.Email, (string?)null)));
        var page = Render(id);
        page.WaitForAssertion(() => Assert.Contains("ben", page.Find("[data-testid='participants']").TextContent));

        var remove = page.InvokeAsync(() => page.Find("button[data-testid='remove']").ClickAsync(new()));
        await AnswerDialogAsync("Remove participant");
        await remove;

        page.WaitForAssertion(() => Assert.Contains("No participants yet.", page.Markup));
        var showCancelled = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains("Show cancelled")).QuerySelector("input")!;
        await page.InvokeAsync(() => showCancelled.ChangeAsync(new() { Value = true }));
        page.WaitForAssertion(() => Assert.Contains("Cancelled", page.Find("[data-testid='participants']").TextContent));
        Assert.Empty(page.Find("[data-testid='participants'] tbody td").QuerySelectorAll(".mud-typography-caption"));
    }

    [Fact]
    public async Task Manager_marks_completed_after_the_start()
    {
        var id = await EventAsync(start: Monday.AddHours(13));
        await RegisterAsync(_ben, id);
        Clock.SetLocal(Monday.AddHours(14));
        var page = Render(id);
        page.WaitForElement("input[data-testid='completed']");

        await page.InvokeAsync(() => page.Find("input[data-testid='completed']").ChangeAsync(new() { Value = true }));

        await EventuallyAsync(async () => (await RegistrationsAsync()).Single().CompletedAt is not null);
    }

    [Fact]
    public async Task Manager_cancels_the_event()
    {
        var id = await EventAsync();
        var page = Render(id);

        var cancel = ClickAsync(page, "Cancel event");
        Dialogs!.WaitForElement("textarea");
        await FillAsync(Dialogs!, "Reason for cancellation", "Teacher ill");
        await ClickAsync(Dialogs!, "Cancel event");
        await cancel;

        page.WaitForAssertion(() => Assert.Contains("This event is cancelled: Teacher ill", page.Markup));
    }

    [Fact]
    public async Task Minimum_is_shown_until_the_deadline_and_an_automatic_cancellation_names_the_reason()
    {
        var start = Monday.AddDays(4).AddHours(14);
        var input = new EventInput("3D printing workshop", null, start, start.AddHours(2), 8, null, _admin.Id, [],
            new EventRegistrationInput(true, MinimumParticipants: 4, MinimumLead: new EventLead(2, TimeUnit.Days)));
        var id = (await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null))).Id!.Value;

        var page = Render(id);
        var deadline = Monday.AddDays(2).AddHours(14);
        Assert.Contains($"At least 4 participants by {deadline:dddd} {deadline:g}", page.Find("[data-testid='minimum']").TextContent);

        Clock.SetLocal(deadline);
        Assert.Equal(1, await WithAsync<EventService, int>(s => s.CancelBelowMinimumAsync()));
        page = Render(id);
        Assert.Empty(page.FindAll("[data-testid='minimum']"));
        Assert.Contains("This event is cancelled: Minimum number of participants not reached", page.Markup);
        Assert.Contains("automatic", page.Find("[data-testid='event-history']").TextContent);
    }

    [Fact]
    public async Task Ended_event_can_be_deleted()
    {
        var id = await EventAsync(start: Monday.AddHours(12));
        Clock.SetLocal(Monday.AddHours(15));
        var page = Render(id);

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.EndsWith("/events?tab=manage", Navigation.Uri));
        Assert.False(await DbAsync(db => db.Events.AnyAsync()));
    }

    [Fact]
    public void Unknown_event_shows_not_found()
    {
        var page = RenderPage<EventPage>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Event not found.", page.Markup));
    }
}
