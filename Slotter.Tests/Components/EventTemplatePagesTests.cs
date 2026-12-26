using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Components.Pages.Events;
using Slotter.Events;

namespace Slotter.Tests.Components;

/// <summary>The event template pages, "Save as template" on the event page and new events from templates (event-template-management-ui).</summary>
public sealed class EventTemplatePagesTests : PageTestContext
{
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        UseOnRendererSide<EventActions>();
        await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter");
    }

    private async Task<int> TemplateAsync(string name, int duration = 90, EventRegistrationInput? registration = null, string? responsible = null)
    {
        var input = new EventTemplateInput(name, "About lasers", duration, 5, null, responsible,
            [new EventResourceInput(_laser, EventResourceMode.Use, null)], registration);
        var result = await WithAsync<EventTemplateService, EventResult>(s => s.SaveAsync(User, null, input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private Task<EventTemplate?> FindAsync(string name) =>
        DbAsync(db => db.EventTemplates.Include(t => t.Resources).Include(t => t.Questions).AsNoTracking().SingleOrDefaultAsync(t => t.Name == name));

    private IRenderedComponent<EventTemplateEdit> RenderForm(int? id = null)
    {
        var page = RenderPage<EventTemplateEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("input");
        return page;
    }

    private IRenderedComponent<EventTemplateList> RenderList()
    {
        var page = RenderPage<EventTemplateList>();
        page.WaitForAssertion(() => Assert.DoesNotContain("mud-progress-linear", page.Markup));
        return page;
    }

    [Fact]
    public async Task List_shows_templates_by_name_and_filters_them()
    {
        await TemplateAsync("Resin workshop", 120);
        await TemplateAsync("Laser cutter introduction");

        var page = RenderList();

        var rows = page.FindAll("[data-testid='templates'] tbody tr");
        Assert.Equal(2, rows.Count);
        Assert.Contains("Laser cutter introduction", rows[0].TextContent);
        Assert.Contains("90 minutes", rows[0].TextContent);
        Assert.Contains("Uses: Laser cutter", rows[0].TextContent);
        Assert.Contains("2 hours", rows[1].TextContent);
        await TypeAsync(page, "Search", "resin");
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='templates'] tbody tr")));
    }

    [Fact]
    public async Task Empty_list()
    {
        var page = RenderList();

        Assert.Contains("No event templates yet.", page.Markup);
    }

    [Fact]
    public async Task New_template_is_saved_with_duration_and_without_responsible_user()
    {
        var page = RenderForm();
        await FillAsync(page, "Name", "Laser cutter introduction");
        await FillAsync(page, "Duration", "2");
        await SelectAsync(page, "Uses", "Laser cutter");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.EndsWith("/events/templates", Navigation.Uri));
        Assert.Contains("Event template saved.", StatusMessages());
        var saved = (await FindAsync("Laser cutter introduction"))!;
        Assert.Equal((120, (string?)null, _laser), (saved.DurationMinutes, saved.ResponsibleUserId, Assert.Single(saved.Resources).ResourceId));
    }

    [Fact]
    public async Task Validation_messages_appear_at_the_fields()
    {
        var page = RenderForm();
        await FillAsync(page, "Duration", "");

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Enter a duration between 1 minute and 365 days.", page.Markup));
        Assert.Contains("Enter a name.", page.Markup);
        Assert.Empty(await DbAsync(db => db.EventTemplates.ToListAsync()));
    }

    [Fact]
    public async Task Edit_changes_the_template()
    {
        var id = await TemplateAsync("Laser cutter introduction");
        var page = RenderForm(id);
        Assert.Equal("Laser cutter introduction", Field(page, "Name").GetAttribute("value"));

        await FillAsync(page, "Name", "Laser refresher");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event template saved.", StatusMessages()));
        Assert.Equal(90, (await FindAsync("Laser refresher"))!.DurationMinutes);
    }

    [Fact]
    public async Task Unknown_template_is_not_found()
    {
        var page = RenderPage<EventTemplateEdit>(p => p.Add(x => x.Id, 999));

        page.WaitForAssertion(() => Assert.Contains("Event template not found.", page.Markup));
    }

    [Fact]
    public async Task Copy_fills_the_form_with_a_copy_name()
    {
        var id = await TemplateAsync("Laser cutter introduction");
        Navigation.NavigateTo($"events/templates/new?copy={id}");
        var page = RenderForm();

        Assert.Equal("Laser cutter introduction (copy)", Field(page, "Name").GetAttribute("value"));
        await FillAsync(page, "Name", "Laser cutter refresher");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event template saved.", StatusMessages()));
        Assert.Equal(2, await DbAsync(db => db.EventTemplates.CountAsync()));
        Assert.Equal(90, (await FindAsync("Laser cutter refresher"))!.DurationMinutes);
    }

    [Fact]
    public async Task Delete_after_confirmation()
    {
        await TemplateAsync("Laser cutter introduction");
        var page = RenderList();

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.Contains("No event templates yet.", page.Markup));
        Assert.Null(await FindAsync("Laser cutter introduction"));
    }

    [Fact]
    public async Task Template_from_an_event_takes_its_values_and_duration()
    {
        var question = new EventQuestionInput("I passed the online quiz", Slotter.Bookings.BookingAttributeType.Checkbox, true);
        var input = new EventInput("Laser cutter introduction", null, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14.5), null, null,
            User.UserId(), [new EventResourceInput(_laser, EventResourceMode.Use, null)], new EventRegistrationInput(true, Questions: [question]));
        var eventId = (await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null))).Id!.Value;
        var eventPage = RenderPage<EventPage>(p => p.Add(x => x.Id, eventId));
        eventPage.WaitForAssertion(() => Assert.Single(eventPage.FindAll($"a[href='events/templates/new?event={eventId}']")));

        Navigation.NavigateTo($"events/templates/new?event={eventId}");
        var page = RenderForm();
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event template saved.", StatusMessages()));
        var saved = (await FindAsync("Laser cutter introduction"))!;
        Assert.Equal((90, "I passed the online quiz"), (saved.DurationMinutes, Assert.Single(saved.Questions).Label));
    }

    [Fact]
    public async Task Save_as_template_needs_the_template_permission()
    {
        var input = new EventInput("Laser cutter introduction", null, Monday.AddDays(1).AddHours(13), Monday.AddDays(1).AddHours(14), null, null,
            User.UserId(), []);
        var eventId = (await WithAsync<EventService, EventResult>(s => s.SaveAsync(User, null, null, input, null))).Id!.Value;
        await ActAsAsync(await App.CreateUserAsync("organizer", Permissions.ManageEvents));

        var page = RenderPage<EventPage>(p => p.Add(x => x.Id, eventId));

        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='edit']")));
        Assert.Empty(page.FindAll("[data-testid='save-as-template']"));
    }

    [Fact]
    public async Task New_event_from_a_template_fills_the_form()
    {
        var id = await TemplateAsync("Laser cutter introduction");
        Navigation.NavigateTo($"events/new?template={id}");
        var page = RenderPage<EventEdit>();
        page.WaitForElement("input");

        Assert.Equal("Laser cutter introduction", Field(page, "Name").GetAttribute("value"));
        await FillAsync(page, "Start time", "13:00");
        Assert.Equal("14:30", Field(page, "End time").GetAttribute("value"));
        await FillAsync(page, "Places", "8");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event saved.", StatusMessages()));
        var saved = await DbAsync(db => db.Events.Include(e => e.Resources).AsNoTracking().SingleAsync());
        Assert.Equal((User.UserId(), (int?)8, _laser), (saved.ResponsibleUserId, saved.Places, Assert.Single(saved.Resources).ResourceId));
    }

    [Fact]
    public async Task New_event_from_a_template_checks_completion_roles_of_the_organizer()
    {
        var laser = (await WithAsync<RoleService, RoleResult>(s => s.SaveAsync(User, null, "Laser", []))).Id!;
        Assert.True((await WithAsync<RoleService, RoleResult>(s => s.AddMemberAsync(User, laser, User.UserId()))).Succeeded);
        var id = await TemplateAsync("Laser cutter introduction", registration: new EventRegistrationInput(true, CompletionRoleIds: [laser]));
        await ActAsAsync(await App.CreateUserAsync("organizer", Permissions.ManageEvents, Permissions.BookResources));
        Navigation.NavigateTo($"events/new?template={id}");
        var page = RenderPage<EventEdit>();
        page.WaitForElement("input");

        await FillAsync(page, "Start time", "13:00");
        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Not saved. Correct the marked errors.", StatusMessages()));
        Assert.Empty(await DbAsync(db => db.Events.ToListAsync()));
    }

    [Fact]
    public async Task New_event_from_an_unknown_template_starts_empty_with_a_hint()
    {
        Navigation.NavigateTo("events/new?template=999");
        var page = RenderPage<EventEdit>();
        page.WaitForElement("input");

        Assert.Contains("Event template not found.", page.Find("[data-testid='template-not-found']").TextContent);
        Assert.Equal("", Field(page, "Name").GetAttribute("value") ?? "");
        Assert.Equal("admin", Field(page, "Responsible").GetAttribute("value"));
    }

    [Fact]
    public async Task New_event_from_a_template_takes_its_questions()
    {
        var question = new EventQuestionInput("Material", Slotter.Bookings.BookingAttributeType.Select, true, Choices: ["Wood", "Acrylic"]);
        var id = await TemplateAsync("Laser cutter introduction", registration: new EventRegistrationInput(true, Questions: [question]));
        Navigation.NavigateTo($"events/new?template={id}");
        var page = RenderPage<EventEdit>();
        page.WaitForElement("input");

        Assert.Equal("Material", Field(page, "Question").GetAttribute("value"));
    }

    [Fact]
    public async Task Template_form_switches_instances_back_to_all()
    {
        var printer = await ResourceAsync("Printer", r => r.Instances = 4);
        var page = RenderForm();
        await FillAsync(page, "Name", "Printing course");
        await SelectAsync(page, "Blocks", "Printer");
        page.WaitForAssertion(() => Assert.Contains("All 4 instances", page.Markup));
        await SwitchAsync(page, "All 4 instances", false);
        page.WaitForAssertion(() => Field(page, "Instances"));
        await SwitchAsync(page, "All 4 instances", true);

        await ClickAsync(page, "Save");

        page.WaitForAssertion(() => Assert.Contains("Event template saved.", StatusMessages()));
        var blocked = Assert.Single((await FindAsync("Printing course"))!.Resources);
        Assert.Equal((printer, EventResourceMode.Block, (int?)null), (blocked.ResourceId, blocked.Mode, blocked.Instances));
    }

    [Fact]
    public async Task Delete_of_a_template_deleted_meanwhile_shows_the_problem()
    {
        var id = await TemplateAsync("Laser cutter introduction");
        var page = RenderList();
        Assert.True((await WithAsync<EventTemplateService, EventResult>(s => s.DeleteAsync(User, id))).Succeeded);

        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.Contains("No event templates yet.", page.Markup));
        Assert.Contains("Event not found.", StatusMessages());
    }

    private static Task SwitchAsync<T>(IRenderedComponent<T> page, string label, bool on) where T : Microsoft.AspNetCore.Components.IComponent
    {
        var input = page.FindAll("label.mud-switch").Single(l => l.TextContent.Contains(label)).QuerySelector("input")!;
        return page.InvokeAsync(() => input.ChangeAsync(new() { Value = on }));
    }

    [Fact]
    public async Task New_event_offers_the_templates()
    {
        var id = await TemplateAsync("Laser cutter introduction");

        var page = RenderPage<EventsPage>();
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='new-event']")), TimeSpan.FromSeconds(5));
        await page.InvokeAsync(() => page.Find("[data-testid='new-event']").ClickAsync(new()));

        var dialogs = Dialogs!;
        dialogs.WaitForAssertion(() =>
        {
            Assert.Contains("90 minutes", Assert.Single(dialogs.FindAll($"a[href='events/new?template={id}']")).TextContent);
            Assert.Single(dialogs.FindAll("a[href='events/new']"));
        }, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task New_event_dialog_searches_the_templates()
    {
        await TemplateAsync("Laser cutter introduction");
        await TemplateAsync("Soldering course");

        var page = RenderPage<EventsPage>();
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='new-event']")), TimeSpan.FromSeconds(5));
        await page.InvokeAsync(() => page.Find("[data-testid='new-event']").ClickAsync(new()));

        var dialogs = Dialogs!;
        dialogs.WaitForAssertion(() => Assert.Equal(2, dialogs.FindAll("[data-testid='new-event-template']").Count), TimeSpan.FromSeconds(5));
        await dialogs.InvokeAsync(() => dialogs.Find("input[data-testid='template-search']").InputAsync(new() { Value = "solder" }));
        dialogs.WaitForAssertion(() => Assert.Contains("Soldering course", Assert.Single(dialogs.FindAll("[data-testid='new-event-template']")).TextContent));
        await dialogs.InvokeAsync(() => dialogs.Find("input[data-testid='template-search']").InputAsync(new() { Value = "xyz" }));
        dialogs.WaitForAssertion(() => Assert.Single(dialogs.FindAll("[data-testid='no-template-match']")));
        Assert.Single(dialogs.FindAll("a[href='events/new']"));
    }
}
