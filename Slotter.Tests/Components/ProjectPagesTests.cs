using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Components.Pages.Projects;
using Slotter.Data;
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
        await ClickAsync(page, "Save");

        await EventuallyAsync(async () => await DbAsync(db => db.Projects.Where(p => p.Id == id).Select(p => p.Budget).SingleAsync()) == 650m);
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

    [Fact]
    public void Payment_choice_is_hidden_without_projects()
    {
        var cut = RenderPage<PaymentChoice>();
        Assert.Empty(cut.FindAll("[data-testid='payment-source']"));
    }
}
