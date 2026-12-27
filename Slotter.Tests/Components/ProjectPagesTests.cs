using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Components.Pages.Projects;
using Slotter.Data;
using Slotter.Events;
using Slotter.Components.Pages.Events;
using Slotter.Projects;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Components;

/// <summary>Project list, form and page, the payment choice and "paid via" (projects-ui, booking-ui).</summary>
public sealed class ProjectPagesTests : PageTestContext
{
    private ApplicationUser _admin = default!, _jdoe = default!, _prof = default!;
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _admin = await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter");
        _jdoe = await App.CreateUserAsync("jdoe", Permissions.BookResources);
        _prof = await App.CreateUserAsync("prof");
    }

    private async Task<int> ProjectAsync(string name = "Drone prototype", decimal budget = 500m, DateOnly? lastDay = null, bool mayOverdraw = false)
    {
        var input = new ProjectInput(name, "Funded project", _prof.Id, [_jdoe.Id], budget, DateOnly.FromDateTime(Monday.AddDays(-7)),
            lastDay ?? DateOnly.FromDateTime(Monday.AddMonths(6)), mayOverdraw);
        var result = await WithAsync<ProjectService, ProjectResult>(s => s.CreateAsync(AccessControlFixture.Principal(_admin), input));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    private async Task<int> ChargedBookingAsync(int project, DateTime start)
    {
        var request = new BookingRequest(_jdoe.Id, start, start.AddHours(1), _laser, [], ProjectId: project, ProjectPurpose: "Print prototype");
        var result = await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(AccessControlFixture.Principal(_jdoe), request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Member_lists_running_projects_and_ended_ones_on_request()
    {
        await ProjectAsync();
        await ProjectAsync("Old project", lastDay: DateOnly.FromDateTime(Monday.AddDays(-1)));
        await ActAsAsync(_jdoe);

        var page = RenderPage<ProjectList>();
        page.WaitForAssertion(() => Assert.Contains("Drone prototype", page.Find("[data-testid='projects']").TextContent));
        Assert.DoesNotContain("Old project", page.Find("[data-testid='projects']").TextContent);
        Assert.Empty(page.FindAll("[data-testid='new-project']"));

        await page.InvokeAsync(() => page.Find("input[data-testid='show-ended']").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true }));
        page.WaitForAssertion(() => Assert.Contains("Old project", page.Find("[data-testid='projects']").TextContent));
    }

    [Fact]
    public async Task Creator_without_overdraft_permission_gets_no_overdraft_field()
    {
        await SignInAsync("creator", Permissions.CreateProjects);
        var page = RenderPage<ProjectEdit>();
        page.WaitForElement("[data-testid='project-name']");
        Assert.Empty(page.FindAll("[data-testid='project-may-overdraw']"));
        Assert.Contains("only users who manage projects", page.Markup);
    }

    [Fact]
    public async Task Edit_without_manage_permission_is_denied()
    {
        var id = await ProjectAsync();
        await SignInAsync("creator", Permissions.CreateProjects);
        var page = RenderPage<ProjectEdit>(p => p.Add(x => x.Id, id));
        page.WaitForAssertion(() => Assert.EndsWith("/account/access-denied", Navigation.Uri));
    }

    [Fact]
    public async Task Manager_changes_the_budget_in_the_form()
    {
        var id = await ProjectAsync();
        var page = RenderPage<ProjectEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='project-budget']");
        Assert.Contains("jdoe", page.Find("[data-testid='project-member-chips']").TextContent);

        await FillAsync(page, "Budget", "650");
        await SelectAsync(page, "Purpose", "Optional");
        await ClickAsync(page, "Save");

        await EventuallyAsync(async () => await DbAsync(db => db.Projects.Where(p => p.Id == id).Select(p => p.Budget).SingleAsync()) == 650m);
        Assert.Equal(ProjectPurposeMode.Optional, await DbAsync(db => db.Projects.Where(p => p.Id == id).Select(p => p.PurposeMode).SingleAsync()));
        Assert.EndsWith($"/projects/{id}", Navigation.Uri);
    }

    [Fact]
    public async Task Project_page_shows_budget_charges_filter_and_history()
    {
        var id = await ProjectAsync();
        await ChargedBookingAsync(id, Monday.AddDays(1).AddHours(13));
        await ChargedBookingAsync(id, Monday.AddDays(2).AddHours(13));

        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='charges']");
        Assert.Equal("€10.00", page.Find("[data-testid='used']").TextContent.Trim());
        Assert.Equal("€490.00", page.Find("[data-testid='remaining']").TextContent.Trim());
        Assert.Equal("€10.00", page.Find("[data-testid='charges-sum']").TextContent.Trim());
        Assert.Contains("Print prototype", page.Find("[data-testid='charges']").TextContent);
        Assert.NotNull(page.Find("[data-testid='project-history']"));

        await page.InvokeAsync(() => page.FindComponents<MudBlazor.MudDatePicker>()[0].Instance.DateChanged.InvokeAsync(Monday.AddDays(2)));
        page.WaitForAssertion(() => Assert.Equal("€5.00", page.Find("[data-testid='charges-sum']").TextContent.Trim()));
    }

    [Fact]
    public async Task Member_sees_the_page_read_only_with_own_charges()
    {
        var id = await ProjectAsync();
        await ChargedBookingAsync(id, Monday.AddDays(1).AddHours(13));
        await ActAsAsync(_jdoe);

        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='charges']");
        Assert.Empty(page.FindAll("[data-testid='edit']"));
        Assert.Empty(page.FindAll("[data-testid='project-history']"));
        Assert.Empty(page.FindAll("[data-testid='charge-user-filter']"));
        Assert.Contains("only your own charges", page.Markup);
    }

    [Fact]
    public async Task Delete_is_refused_while_the_project_has_charges()
    {
        var id = await ProjectAsync();
        await ChargedBookingAsync(id, Monday.AddDays(1).AddHours(13));

        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='delete']");
        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;
        Assert.Contains("The project has charges.", StatusMessages());
    }

    [Fact]
    public async Task Booking_details_show_paid_via_the_project()
    {
        var id = await ChargedBookingAsync(await ProjectAsync(), Monday.AddDays(1).AddHours(13));
        var page = RenderPage<BookingDetailsPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='booking-payment']");
        Assert.StartsWith("paid via Drone prototype", page.Find("[data-testid='booking-payment'] td").TextContent.Trim());
        Assert.Equal("Print prototype", page.Find("[data-testid='booking-purpose'] td").TextContent.Trim());
        Assert.Empty(page.FindAll("[data-testid='booking-payment-toggle']"));
    }

    [Fact]
    public void Payment_choice_lists_projects_and_disables_those_without_budget()
    {
        string? choice = null;
        var cut = RenderPage<PaymentChoice>(p => p
            .Add(x => x.Projects, [new PaymentProject(1, "Drone prototype", 400m, true), new PaymentProject(2, "Empty", 0m, false),
                new PaymentProject(3, "Small", 3m, false)])
            .Add(x => x.ChoiceChanged, (string? value) => choice = value));

        cut.Find(".mud-input-control").MouseDown();
        var items = Popovers!.FindAll(".mud-list-item").Select(i => i.TextContent.Trim()).ToList();
        Assert.Equal(["Pay yourself", "Drone prototype (€400.00 left)", "Empty (no budget left)", "Small (only €3.00 left)"], items);
        Popovers.FindAll(".mud-list-item")[1].Click();
        Assert.Equal(PaymentChoice.ValueOf(1), choice);
        Assert.Equal(1, PaymentChoice.ProjectIdOf(choice));
        Assert.Null(PaymentChoice.ProjectIdOf(PaymentChoice.Self));
    }

    [Theory]
    [InlineData(ProjectPurposeMode.Required, true, true)]
    [InlineData(ProjectPurposeMode.Optional, true, false)]
    [InlineData(ProjectPurposeMode.None, false, false)]
    public void Payment_choice_asks_for_the_purpose_as_the_project_says(ProjectPurposeMode mode, bool shown, bool required)
    {
        var cut = RenderPage<PaymentChoice>(p => p
            .Add(x => x.Projects, [new PaymentProject(1, "Drone prototype", 400m, true, mode)])
            .Add(x => x.Choice, PaymentChoice.ValueOf(1)));

        var fields = cut.FindComponents<MudBlazor.MudTextField<string>>();
        Assert.Equal(shown, fields.Count == 1);
        Assert.Equal(required, fields.Any(f => f.Instance.Required));
    }

    [Fact]
    public void Payment_choice_is_hidden_without_projects()
    {
        var cut = RenderPage<PaymentChoice>();
        Assert.Empty(cut.FindAll("[data-testid='payment-source']"));
    }

    private async Task<int> FeeEventAsync(int? project = null, ApplicationUser? responsible = null)
    {
        var start = Monday.AddDays(1).AddHours(13);
        var input = new EventInput("Drone workshop", null, start, start.AddHours(2), 8, project is null ? 20m : null, (responsible ?? _admin).Id,
            project is null ? [] : [new EventResourceInput(_laser, EventResourceMode.Use, null)], new EventRegistrationInput(true), project);
        var result = await WithAsync<EventService, EventResult>(s => s.SaveAsync(AccessControlFixture.Principal(_admin), null, null, input, null));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
        return result.Id!.Value;
    }

    [Fact]
    public async Task Member_registers_and_charges_the_fee_to_a_project()
    {
        var project = await ProjectAsync();
        var ev = await FeeEventAsync();
        UseOnRendererSide<EventActions>();
        await ActAsAsync(_jdoe);

        var page = RenderPage<EventPage>(p => p.Add(x => x.Id, ev));
        page.WaitForElement("[data-testid='payment-source']");
        await SelectAsync(page, "Payment", "Drone prototype (€500.00 left)");
        page.WaitForElement("[data-testid='payment-purpose']");
        await FillAsync(page, "Purpose", "Training");
        await ClickAsync(page, "Register");

        await EventuallyAsync(async () => await DbAsync(db => db.EventRegistrations.AnyAsync(r => r.EventId == ev && r.ProjectId == project)));
        page.WaitForAssertion(() => Assert.Contains("paid via Drone prototype", page.Markup));
    }

    [Fact]
    public async Task Event_form_shows_and_removes_the_project()
    {
        var project = await ProjectAsync();
        await WithAsync<ProjectService, ProjectResult>(s => s.ChangeAsync(AccessControlFixture.Principal(_admin), project,
            new ProjectInput("Drone prototype", "Funded project", _prof.Id, [_jdoe.Id, _admin.Id], 500m, DateOnly.FromDateTime(Monday.AddDays(-7)),
                DateOnly.FromDateTime(Monday.AddMonths(6)), false)));
        var ev = await FeeEventAsync(project);
        UseOnRendererSide<EventActions>();

        var page = RenderPage<EventEdit>(p => p.Add(x => x.Id, ev));
        page.WaitForElement("[data-testid='event-project']");
        page.WaitForAssertion(() => Assert.Contains("Drone prototype", page.Find("[data-testid='event-project']").OuterHtml + page.Find("[data-testid='event-project']").Closest(".mud-input-control")!.OuterHtml));
        await SelectAsync(page, "Project", "None");
        await ClickAsync(page, "Save");

        await EventuallyAsync(async () => await DbAsync(db => db.Events.Where(e => e.Id == ev).Select(e => e.ProjectId).SingleAsync()) == null);
    }

    [Fact]
    public async Task Edit_form_ends_the_charge_when_the_total_drops_to_zero()
    {
        var project = await ProjectAsync();
        var booking = await ChargedBookingAsync(project, Monday.AddDays(1).AddHours(13));
        await DbAsync(async db => { (await db.Resources.SingleAsync(r => r.Id == _laser)).Price = 0m; return await db.SaveChangesAsync(); });

        var page = RenderPage<BookingEdit>(p => p.Add(x => x.Id, booking));
        page.WaitForElement("[role='combobox']");
        page.WaitForAssertion(() => Assert.Contains("The booking is possible.", page.Markup));
        Assert.Empty(page.FindAll("[data-testid='payment-source']"));
        await SelectAsync(page, "End", "14:30");
        page.WaitForAssertion(() => Assert.Contains("The booking is possible.", page.Markup));
        await ClickAsync(page, "Save changes");

        await EventuallyAsync(async () => await DbAsync(db => db.Bookings.Where(b => b.Id == booking).Select(b => b.ProjectId).SingleAsync()) == null);
    }

    [Fact]
    public async Task Manager_creates_a_project_after_fixing_the_name()
    {
        var page = RenderPage<ProjectEdit>();
        page.WaitForElement("[data-testid='project-name']");
        await FillAsync(page, "Budget", "100");
        await ClickAsync(page, "Save");
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(".mud-input-error")));

        await FillAsync(page, "Name", "Solar boat");
        await page.InvokeAsync(() => page.FindComponents<MudBlazor.MudAutocomplete<BookingPerson>>()[0].Instance.ValueChanged
            .InvokeAsync(new BookingPerson(_prof.Id, "prof", null)));
        var dates = page.FindComponents<MudBlazor.MudDatePicker>();
        await page.InvokeAsync(() => dates[0].Instance.DateChanged.InvokeAsync(Monday));
        await page.InvokeAsync(() => dates[1].Instance.DateChanged.InvokeAsync(Monday.AddMonths(3)));
        await ClickAsync(page, "Save");

        await EventuallyAsync(async () => await DbAsync(db => db.Projects.AnyAsync(p => p.Name == "Solar boat" && p.OwnerId == _prof.Id && p.Budget == 100m)));
    }

    [Fact]
    public async Task Project_without_charges_is_deleted_from_its_page()
    {
        var id = await ProjectAsync();
        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='delete']");
        var delete = ClickAsync(page, "Delete");
        await AnswerDialogAsync("Delete");
        await delete;

        page.WaitForAssertion(() => Assert.EndsWith("/projects", Navigation.Uri));
        Assert.False(await DbAsync(db => db.Projects.AnyAsync()));
    }

    [Fact]
    public async Task Owner_filters_charges_by_user_and_cannot_open_bookings_of_others()
    {
        var id = await ProjectAsync();
        await ChargedBookingAsync(id, Monday.AddDays(1).AddHours(13));
        await ActAsAsync(_prof);

        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='charges']");
        Assert.Empty(page.Find("[data-testid='charges']").QuerySelectorAll("a"));
        await SelectAsync(page, "User", "jdoe");
        page.WaitForAssertion(() => Assert.Equal("€5.00", page.Find("[data-testid='charges-sum']").TextContent.Trim()));
    }

    [Fact]
    public async Task Unknown_project_shows_not_found()
    {
        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, 999));
        page.WaitForAssertion(() => Assert.Contains("not found", page.Markup, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task History_names_every_changed_field()
    {
        var id = await ProjectAsync();
        var input = new ProjectInput("Drone frame", "Other text", _jdoe.Id, [_prof.Id], 600m, DateOnly.FromDateTime(Monday),
            DateOnly.FromDateTime(Monday.AddMonths(7)), true, ProjectPurposeMode.None);
        Assert.True((await WithAsync<ProjectService, ProjectResult>(s => s.ChangeAsync(AccessControlFixture.Principal(_admin), id, input))).Succeeded);

        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='project-history']");
        var history = page.Find("[data-testid='project-history']").TextContent;
        foreach (var label in new[] { "Name", "Description", "Owner", "Members", "Budget", "Period", "Purpose", "May be overdrawn" })
        {
            Assert.Contains(label, history);
        }

        foreach (var panel in page.FindComponents<MudBlazor.MudExpansionPanel>())
        {
            await page.InvokeAsync(() => panel.Instance.ExpandAsync());
        }

        page.WaitForAssertion(() => Assert.Contains("jdoe", page.Find("[data-testid='project-history']").TextContent));
        Assert.Contains("Yes", page.Find("[data-testid='project-history']").TextContent);
        Assert.Contains("Not asked", page.Find("[data-testid='project-history']").TextContent);
        Assert.Equal("Not asked", page.Find("[data-testid='purpose-mode']").TextContent);
    }

    [Fact]
    public async Task List_search_and_form_member_search()
    {
        await ProjectAsync();
        await ProjectAsync("Solar boat");
        var list = RenderPage<ProjectList>();
        list.WaitForAssertion(() => Assert.Contains("Solar boat", list.Find("[data-testid='projects']").TextContent));
        await TypeAsync(list, "Search", "drone");
        list.WaitForAssertion(() => Assert.DoesNotContain("Solar boat", list.Find("[data-testid='projects']").TextContent));

        var form = RenderPage<ProjectEdit>();
        form.WaitForElement("[data-testid='project-name']");
        var searches = form.FindComponents<MudBlazor.MudAutocomplete<BookingPerson>>();
        Assert.Contains(await searches[0].Instance.SearchFunc!("prof", CancellationToken.None), p => p.Id == _prof.Id);
        var found = (await searches[1].Instance.SearchFunc!("jdoe", CancellationToken.None)).Single(p => p.Id == _jdoe.Id);
        await form.InvokeAsync(() => searches[1].Instance.ValueChanged.InvokeAsync(found));
        form.WaitForAssertion(() => Assert.Contains("jdoe", form.Find("[data-testid='project-member-chips']").TextContent));
        Assert.DoesNotContain(await searches[1].Instance.SearchFunc!("jdoe", CancellationToken.None), p => p.Id == _jdoe.Id);
        var chips = form.FindComponent<MudBlazor.MudChipSet<string>>();
        var chip = form.FindComponents<MudBlazor.MudChip<string>>().Single();
        await form.InvokeAsync(() => chips.Instance.OnClose.InvokeAsync(chip.Instance));
        form.WaitForAssertion(() => Assert.DoesNotContain("jdoe", form.Find("[data-testid='project-member-chips']").TextContent));
    }

    private async Task AddAdminAsync(int project) =>
        Assert.True((await WithAsync<ProjectService, ProjectResult>(s => s.ChangeAsync(AccessControlFixture.Principal(_admin), project,
            new ProjectInput("Drone prototype", "Funded project", _prof.Id, [_jdoe.Id, _admin.Id], 500m, DateOnly.FromDateTime(Monday.AddDays(-7)),
                DateOnly.FromDateTime(Monday.AddMonths(6)), false)))).Succeeded);

    private async Task RemoveMembersAsync(int project) =>
        Assert.True((await WithAsync<ProjectService, ProjectResult>(s => s.ChangeAsync(AccessControlFixture.Principal(_admin), project,
            new ProjectInput("Drone prototype", "Funded project", _prof.Id, [], 500m, DateOnly.FromDateTime(Monday.AddDays(-7)),
                DateOnly.FromDateTime(Monday.AddMonths(6)), false)))).Succeeded);

    [Fact]
    public async Task Event_page_shows_the_project_and_participants_paid_via()
    {
        var project = await ProjectAsync();
        await AddAdminAsync(project);
        var projectEvent = await FeeEventAsync(project);
        var feeEvent = await FeeEventAsync();
        var registered = await WithAsync<EventRegistrationService, RegistrationResult>(s => s.RegisterAsync(AccessControlFixture.Principal(_jdoe),
            feeEvent, new Dictionary<string, string?>(), false, new RegistrationCharge(project, "Training")));
        Assert.True(registered.Succeeded);
        UseOnRendererSide<EventActions>();

        var page = RenderPage<EventPage>(p => p.Add(x => x.Id, projectEvent));
        page.WaitForAssertion(() => Assert.Contains("Drone prototype", page.Find("[data-testid='event-project']").TextContent));

        var participants = RenderPage<EventPage>(p => p.Add(x => x.Id, feeEvent));
        participants.WaitForAssertion(() => Assert.Contains("paid via Drone prototype", participants.Find("[data-testid='paid-via']").TextContent));
        Assert.Equal("Training", participants.Find("[data-testid='purpose']").TextContent.Trim());
    }

    [Fact]
    public async Task Waiting_entry_reserves_the_fee_and_registering_needs_a_payment_choice()
    {
        var project = await ProjectAsync();
        var start = Monday.AddDays(1).AddHours(13);
        var input = new EventInput("Small workshop", null, start, start.AddHours(2), 1, 20m, _admin.Id, [], new EventRegistrationInput(true), null);
        var ev = (await WithAsync<EventService, EventResult>(s => s.SaveAsync(AccessControlFixture.Principal(_admin), null, null, input, null))).Id!.Value;
        var feeEvent = await FeeEventAsync();
        Assert.True((await WithAsync<EventRegistrationService, RegistrationResult>(s => s.RegisterAsync(AccessControlFixture.Principal(_admin),
            ev, new Dictionary<string, string?>(), false))).Succeeded);
        Assert.True((await WithAsync<EventRegistrationService, RegistrationResult>(s => s.JoinWaitingListAsync(AccessControlFixture.Principal(_jdoe),
            ev, new Dictionary<string, string?>(), false, new RegistrationCharge(project, "Training")))).Succeeded);
        UseOnRendererSide<EventActions>();
        await ActAsAsync(_jdoe);

        var page = RenderPage<EventPage>(p => p.Add(x => x.Id, ev));
        page.WaitForAssertion(() => Assert.Contains("Drone prototype", page.Find("[data-testid='own-payment']").TextContent));

        var projectPage = RenderPage<ProjectPage>(p => p.Add(x => x.Id, project));
        projectPage.WaitForAssertion(() => Assert.NotEmpty(projectPage.FindAll("[data-testid='charge-state']")));

        var register = RenderPage<EventPage>(p => p.Add(x => x.Id, feeEvent));
        register.WaitForElement("[data-testid='payment-source']");
        await ClickAsync(register, "Register");
        Assert.False(await DbAsync(db => db.EventRegistrations.AnyAsync(r => r.EventId == feeEvent && r.UserId == _jdoe.Id)));
    }

    [Fact]
    public async Task Project_page_filters_charges_up_to_a_day()
    {
        var id = await ProjectAsync();
        await ChargedBookingAsync(id, Monday.AddDays(1).AddHours(13));
        await ChargedBookingAsync(id, Monday.AddDays(2).AddHours(13));

        var page = RenderPage<ProjectPage>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[data-testid='charges']");
        await page.InvokeAsync(() => page.FindComponents<MudBlazor.MudDatePicker>()[1].Instance.DateChanged.InvokeAsync(Monday.AddDays(1)));
        page.WaitForAssertion(() => Assert.Equal("€5.00", page.Find("[data-testid='charges-sum']").TextContent.Trim()));
    }

    [Fact]
    public async Task Current_projects_stay_listed_after_access_ends()
    {
        var project = await ProjectAsync();
        await AddAdminAsync(project);
        var start = Monday.AddDays(2).AddHours(13);
        var booking = await ChargedBookingAsync(project, start);
        var ev = await FeeEventAsync(project);
        await RemoveMembersAsync(project);

        var bookingChoices = await WithAsync<BookingService, List<PaymentProject>>(s => s.GetPaymentProjectsAsync(_jdoe.Id, start, start.AddHours(1), 5m, booking));
        Assert.False(Assert.Single(bookingChoices, p => p.Id == project).Selectable);
        var eventChoices = await WithAsync<EventService, List<PaymentProject>>(s => s.GetProjectChoicesAsync(AccessControlFixture.Principal(_admin),
            _admin.Id, start, start.AddHours(2), ev));
        Assert.Contains(eventChoices, p => p.Id == project);
        Assert.Empty(await WithAsync<EventRegistrationService, List<PaymentProject>>(s => s.GetPaymentProjectsAsync(
            new System.Security.Claims.ClaimsPrincipal(), ev)));
    }

    [Fact]
    public async Task Charges_with_a_long_purpose_or_an_unknown_project_are_refused()
    {
        var project = await ProjectAsync();
        var start = Monday.AddDays(1).AddHours(13);
        var longPurpose = new BookingRequest(_jdoe.Id, start, start.AddHours(1), _laser, [], ProjectId: project,
            ProjectPurpose: new string('x', Project.PurposeMaxLength + 1));
        var result = await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(AccessControlFixture.Principal(_jdoe), longPurpose));
        Assert.Contains(result.Problems, p => p.Code == BookingProblemCode.PurposeTooLong);

        var unknown = longPurpose with { ProjectId = 99999, ProjectPurpose = "Print" };
        result = await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(AccessControlFixture.Principal(_jdoe), unknown));
        Assert.Contains(result.Problems, p => p.Code == BookingProblemCode.ProjectNotAvailable);
    }
}
