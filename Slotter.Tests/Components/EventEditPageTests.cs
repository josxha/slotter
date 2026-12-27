using Slotter.Time;
using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Events;
using Slotter.Data;
using Slotter.Events;

namespace Slotter.Tests.Components;

/// <summary>The event form: create, resources and conflicts, registration questions, copy, cancel and delete (events, event-registration).</summary>
public sealed class EventEditPageTests : PageTestContext
{
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        UseOnRendererSide<EventActions>();
        await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter");
    }

    private IRenderedComponent<EventEdit> Render(int? id = null)
    {
        var page = RenderPage<EventEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    private async Task<int> EventAsync(string name, DateTime start, DateTime end, EventRegistrationInput? registration = null)
    {
        var input = new EventInput(name, "About lasers", start, end, 8, null, User.UserId(), [new EventResourceInput(_laser, EventResourceMode.Use, null)], registration);
        var result = await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private Task<Event?> FindAsync(string name) => DbAsync(db => db.Events.Include(e => e.Questions).Include(e => e.Resources).Include(e => e.RegistrationRoles).AsNoTracking()
        .SingleOrDefaultAsync(e => e.Name == name));

    /// <summary>Sets the time to 13:00–14:00, inside the opening hours of the resources.</summary>
    private static async Task InOpeningHoursAsync(IRenderedComponent<EventEdit> page)
    {
        await FillAsync(page, "Start time", "13:00");
        await FillAsync(page, "End time", "14:00");
    }

    private static Task SwitchAsync(IRenderedComponent<EventEdit> page, string label, bool on)
    {
        var input = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains(label)).QuerySelector("input")!;
        return page.InvokeAsync(() => input.ChangeAsync(new() { Value = on }));
    }

    [Fact]
    public async Task German_fee_takes_a_point_and_shows_a_comma()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        var page = Render();

        await FillAsync(page, "Gebühr pro Person", "7.5");

        page.WaitForAssertion(() => Assert.Equal("7,50", Field(page, "Gebühr pro Person").GetAttribute("value")));
    }

    [Fact]
    public async Task New_event_is_saved_with_the_actor_as_responsible()
    {
        var page = Render();
        await FillAsync(page, "Name", "Laser introduction");
        await InOpeningHoursAsync(page);
        await SelectAsync(page, "Uses", "Laser cutter");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("/events/", Navigation.Uri));
        Assert.Contains("Event saved.", StatusMessages());
        var saved = (await FindAsync("Laser introduction"))!;
        Assert.Equal(User.UserId(), saved.ResponsibleUserId);
        Assert.Equal(Monday.AddHours(13), saved.Start);
    }

    [Fact]
    public async Task Start_and_end_keep_the_duration()
    {
        var page = Render();

        await FillAsync(page, "Start time", "13:00");
        Assert.Equal("14:00", Field(page, "End time").GetAttribute("value"));

        await FillAsync(page, "End time", "12:30");
        Assert.Equal("11:30", Field(page, "Start time").GetAttribute("value"));

        await FillAsync(page, "End time", "15:00");
        Assert.Equal("11:30", Field(page, "Start time").GetAttribute("value"));
    }

    [Fact]
    public async Task Stored_event_shows_a_fixed_period()
    {
        Clock.SetLocal(Monday.AddHours(12));
        var id = await EventAsync("Laser introduction", Monday.AddHours(13), Monday.AddHours(15));
        var page = Render(id);

        foreach (var label in new[] { "Start date", "Start time", "End date", "End time" })
        {
            Assert.True(Field(page, label).HasAttribute("readonly"), label);
        }

        Assert.False(Field(Render(), "Start date").HasAttribute("readonly"));
    }

    [Fact]
    public async Task No_registration_hides_the_settings()
    {
        var page = Render();
        Assert.Empty(page.FindAll("[data-testid='completion-role']"));

        await ChooseAsync(page, "All signed-in users can register");
        Assert.NotEmpty(page.FindAll("[data-testid='completion-role']"));
        Assert.Empty(page.FindAll("[data-testid='access-role-select']"));

        await ChooseAsync(page, "No registration required");
        Assert.Empty(page.FindAll("[data-testid='completion-role']"));
    }

    [Fact]
    public async Task Several_completion_roles_are_offered_from_the_roles_the_user_holds()
    {
        foreach (var name in new[] { "Workshop basics", "Laser", "Other" })
        {
            await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(new IdentityRole(name)));
        }

        await WithAsync<UserManager<ApplicationUser>, IdentityResult>(async u =>
            await u.AddToRolesAsync((await u.FindByIdAsync(User.UserId()!))!, ["Workshop basics", "Laser"]));
        var page = Render();
        await FillAsync(page, "Name", "Workshop introduction");
        await InOpeningHoursAsync(page);
        await SelectAsync(page, "Uses", "Laser cutter");
        await ChooseAsync(page, "All signed-in users can register");

        await SelectAsync(page, "Roles on completion", "Workshop basics");
        var popovers = Popovers!;
        Assert.DoesNotContain(popovers.FindAll(".mud-list-item"), i => i.TextContent.Trim() == "Other");
        await popovers.InvokeAsync(() => popovers.FindAll(".mud-list-item").First(i => i.TextContent.Trim() == "Laser").ClickAsync(new()));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("/events/", Navigation.Uri));
        var saved = await DbAsync(db => db.Events.Include(e => e.CompletionRoles).AsNoTracking().SingleAsync(e => e.Name == "Workshop introduction"));
        var names = await DbAsync(db => db.Roles.Where(r => saved.CompletionRoles.Select(c => c.RoleId).Contains(r.Id)).Select(r => r.Name).ToListAsync());
        Assert.Equal(["Laser", "Workshop basics"], names.Order());
    }

    [Fact]
    public async Task Minimum_with_deadline_is_saved_and_hidden_without_registration()
    {
        var page = Render();
        Assert.Empty(page.FindAll("[data-testid='minimum']"));
        await FillAsync(page, "Name", "3D printing workshop");
        await InOpeningHoursAsync(page);
        await SelectAsync(page, "Uses", "Laser cutter");
        await ChooseAsync(page, "All signed-in users can register");
        await FillAsync(page, "Minimum participants", "4");
        await FillAsync(page, "Deadline before the start", "2");
        await SelectAsync(page, "Unit", "hours");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event saved.", StatusMessages()));
        var saved = (await FindAsync("3D printing workshop"))!;
        Assert.Equal((4, new EventLead(2, TimeUnit.Hours)), (saved.MinimumParticipants, saved.MinimumLead));

        var edit = Render(saved.Id);
        Assert.Equal("4", Field(edit, "Minimum participants").GetAttribute("value"));
        await ChooseAsync(edit, "No registration required");
        Assert.Empty(edit.FindAll("[data-testid='minimum']"));
    }

    [Fact]
    public async Task Minimum_not_below_the_places_is_marked()
    {
        var page = Render();
        await FillAsync(page, "Name", "3D printing workshop");
        await InOpeningHoursAsync(page);
        await ChooseAsync(page, "All signed-in users can register");
        await FillAsync(page, "Places", "4");
        await FillAsync(page, "Minimum participants", "3");
        await FillAsync(page, "Deadline before the start", "1");
        await FillAsync(page, "Places", "3");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Enter a number from 1 to 2, below the places.", page.Markup));
        Assert.Null(await FindAsync("3D printing workshop"));
    }

    [Fact]
    public async Task One_place_allows_no_minimum()
    {
        var page = Render();
        await FillAsync(page, "Name", "3D printing workshop");
        await InOpeningHoursAsync(page);
        await ChooseAsync(page, "All signed-in users can register");
        await FillAsync(page, "Places", "2");
        await FillAsync(page, "Minimum participants", "1");
        await FillAsync(page, "Deadline before the start", "1");
        await FillAsync(page, "Places", "1");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("A minimum needs at least 2 places.", page.Markup));
        Assert.Null(await FindAsync("3D printing workshop"));
    }

    [Fact]
    public async Task Missing_name_is_marked()
    {
        var page = Render();

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.Contains("Enter a name.", page.Markup);
    }

    [Fact]
    public async Task Blocking_a_booked_resource_lists_the_booking_and_cancels_it_on_confirmation()
    {
        var ben = await App.CreateUserAsync("ben", Permissions.BookResources);
        var booking = await BookAsync(ben, _laser, Monday.AddHours(13), Monday.AddHours(14));
        var page = Render();
        await FillAsync(page, "Name", "Maintenance course");
        await FillAsync(page, "Start time", "12:00");
        await FillAsync(page, "End time", "15:00");
        await SelectAsync(page, "Blocks", "Laser cutter");

        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Affected bookings", page.Markup));
        await ClickAsync(page, "Abort");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.Contains("Affected bookings", page.Markup));
        await ClickAsync(page, "Cancel all");
        await ClickAsync(page, "Confirm and save");

        page.WaitForAssertion(() => Assert.Contains("Event saved, 1 booking(s) cancelled.", StatusMessages()));
        Assert.True(await DbAsync(db => db.Bookings.AnyAsync(b => b.Id == booking && b.CancelledAt != null)));
    }

    [Fact]
    public async Task Instances_of_a_blocked_resource_sit_below_blocks()
    {
        await ResourceAsync("Scanner", r => r.Instances = 2);
        var page = Render();

        await SelectAsync(page, "Blocks", "Scanner");

        page.WaitForAssertion(() => Assert.Contains("All 2 instances", page.Find("[data-testid='instances-block']").TextContent));
        Assert.Empty(page.FindAll("[data-testid='instances-use']"));
        var markup = page.Markup;
        Assert.True(markup.IndexOf("resources-block", StringComparison.Ordinal) < markup.IndexOf("instances-block", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Resource_used_and_blocked_with_instances_per_selection()
    {
        var group = await SaveGroupAsync(new ResourceGroup { Name = "Printers" });
        var printer = await ResourceAsync("Printer", r => { r.GroupId = group.Id; r.Instances = 4; });
        var page = Render();
        await FillAsync(page, "Name", "Printing course");
        await InOpeningHoursAsync(page);

        await SelectAsync(page, "Blocks", "Printer");
        // The first "Printers" chip belongs to "Uses".
        await page.InvokeAsync(() => page.FindAll(".mud-chip").First(c => c.TextContent.Contains("Printers")).ClickAsync(new()));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("label.mud-switch").Count(l => l.TextContent.Contains("All 4 instances"))));
        foreach (var testId in new[] { "instances-use", "instances-block" })
        {
            var input = page.Find($"[data-testid='{testId}'] label.mud-switch input");
            await page.InvokeAsync(() => input.ChangeAsync(new() { Value = false }));
        }

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event saved.", StatusMessages()));
        var saved = (await FindAsync("Printing course"))!.Resources.OrderBy(r => r.Mode).ToList();
        Assert.Equal([(printer, EventResourceMode.Use, (int?)1), (printer, EventResourceMode.Block, (int?)1)],
            saved.Select(r => (r.ResourceId, r.Mode, r.Instances)));
    }

    [Fact]
    public async Task Group_and_instances_of_a_used_resource()
    {
        var group = await SaveGroupAsync(new ResourceGroup { Name = "Printers" });
        var printer = await ResourceAsync("Printer", r => { r.GroupId = group.Id; r.Instances = 4; });
        var page = Render();
        await FillAsync(page, "Name", "Printing course");
        await InOpeningHoursAsync(page);

        await page.InvokeAsync(() => page.FindAll(".mud-chip").First(c => c.TextContent.Contains("Printers")).ClickAsync(new()));
        page.WaitForAssertion(() => Assert.Contains("All 4 instances", page.Markup));
        await SwitchAsync(page, "All 4 instances", false);
        await FillAsync(page, "Instances", "2");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event saved.", StatusMessages()));
        var used = Assert.Single((await FindAsync("Printing course"))!.Resources);
        Assert.Equal((printer, EventResourceMode.Use, (int?)2), (used.ResourceId, used.Mode, used.Instances));
    }

    [Fact]
    public async Task Registration_with_roles_and_questions()
    {
        var members = new IdentityRole("Members");
        await WithAsync<RoleManager<IdentityRole>, IdentityResult>(r => r.CreateAsync(members));
        var page = Render();
        await FillAsync(page, "Name", "Laser introduction");
        await InOpeningHoursAsync(page);
        await SelectAsync(page, "Uses", "Laser cutter");
        await page.InvokeAsync(() => page.Find("input[data-testid='access-roles']").ClickAsync(new()));
        await SelectAsync(page, "Who may register", "Members");

        for (var i = 0; i < 3; i++)
        {
            await ClickAsync(page, "Add question");
        }

        await page.InvokeAsync(() => page.FindAll("input[data-testid='question-label']")[0].ChangeAsync(new() { Value = "Material" }));
        await page.InvokeAsync(() => page.FindAll("input[data-testid='question-label']")[1].ChangeAsync(new() { Value = "Experience" }));
        await page.InvokeAsync(() => page.FindAll("input[data-testid='question-label']")[2].ChangeAsync(new() { Value = "Remove me" }));
        await SelectAsync(page, "Type", "Selection", nth: 0);
        await page.InvokeAsync(() => page.Find("textarea[data-testid='question-choices']").ChangeAsync(new() { Value = "Wood\nAcrylic" }));
        await page.InvokeAsync(() => page.FindAll("button[aria-label='Move down']")[0].ClickAsync(new()));
        await page.InvokeAsync(() => page.FindAll("[data-testid='question'] button[aria-label='Delete']")[2].ClickAsync(new()));
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event saved.", StatusMessages()));
        var saved = (await FindAsync("Laser introduction"))!;
        Assert.True(saved.RegistrationEnabled);
        Assert.Equal(EventRegistrationAccess.Roles, saved.RegistrationAccess);
        Assert.Equal(members.Id, Assert.Single(saved.RegistrationRoles).RoleId);
        Assert.Equal(["Experience", "Material"], saved.Questions.OrderBy(q => q.Position).Select(q => q.Label));
        Assert.Equal(["Wood", "Acrylic"], saved.Questions.Single(q => q.Label == "Material").Choices);
        Assert.Equal(BookingAttributeType.Select, saved.Questions.Single(q => q.Label == "Material").Type);
    }

    [Fact]
    public async Task Text_question_without_label_and_missing_role_are_reported()
    {
        var page = Render();
        await FillAsync(page, "Name", "Laser introduction");
        await page.InvokeAsync(() => page.Find("input[data-testid='access-roles']").ClickAsync(new()));
        await ClickAsync(page, "Add question");
        await SelectAsync(page, "Type", "Text");
        page.WaitForAssertion(() => Assert.Contains("Maximum length", page.Markup));

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.Contains("Select at least one role.", page.Markup);
        Assert.Contains("Enter the question.", page.Markup);
        Assert.Null(await FindAsync("Laser introduction"));
    }

    [Fact]
    public async Task Copy_fills_the_form()
    {
        var id = await EventAsync("Laser introduction", Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(15));
        Navigation.NavigateTo($"events/new?copy={id}");
        var page = Render();

        Assert.Equal("Laser introduction", Field(page, "Name").GetAttribute("value"));
        await FillAsync(page, "Name", "Laser introduction 2");
        await FillAsync(page, "Start time", "16:00");
        await FillAsync(page, "End time", "17:00");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event saved.", StatusMessages()));
        Assert.Equal(_laser, Assert.Single((await FindAsync("Laser introduction 2"))!.Resources).ResourceId);
    }

    [Fact]
    public async Task Cancelled_event_is_read_only()
    {
        var id = await EventAsync("Laser introduction", Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(15));
        var page = Render(id);

        var cancel = ClickAsync(page, "Cancel event");
        Dialogs!.WaitForElement("textarea");
        await FillAsync(Dialogs!, "Reason for cancellation", "Teacher ill");
        await ClickAsync(Dialogs!, "Cancel event");
        await cancel;

        page.WaitForAssertion(() => Assert.Contains("This event is cancelled: Teacher ill", page.Markup));
        Assert.Contains("Event cancelled.", StatusMessages());
        Assert.DoesNotContain(page.FindAll("button"), b => b.TextContent.Trim() == "Save");
    }

    [Fact]
    public async Task Ended_event_is_read_only_and_can_be_deleted()
    {
        var id = await EventAsync("Laser introduction", Monday.AddHours(12), Monday.AddHours(13));
        Clock.SetLocal(Monday.AddHours(14));
        var page = Render(id);
        Assert.Contains("Ended events cannot be changed.", page.Markup);

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.EndsWith("/events?tab=manage", Navigation.Uri));
        Assert.Contains("Event deleted.", StatusMessages());
        Assert.Null(await FindAsync("Laser introduction"));
    }

    [Fact]
    public void Unknown_event_shows_not_found()
    {
        var page = RenderPage<EventEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Event not found.", page.Markup));
    }
}
