using Bunit;
using Slotter.Authorization;
using Slotter.Components.Pages.Events;
using Slotter.Events;

namespace Slotter.Tests.Components;

/// <summary>The events page: "New event" next to the title for event managers (event-management-ui).</summary>
public sealed class EventsPageTests : PageTestContext
{
    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        UseOnRendererSide<EventActions>();
    }

    private IRenderedComponent<EventsPage> Render()
    {
        var page = RenderPage<EventsPage>();
        page.WaitForAssertion(() => Assert.DoesNotContain("mud-progress-linear", page.Markup));
        return page;
    }

    [Fact]
    public async Task Manager_gets_new_event_on_the_first_tab()
    {
        await SignInAsync("admin", Permissions.ManageEvents);

        var page = Render();

        page.WaitForAssertion(() => Assert.Single(page.FindAll("a[href='events/new']")));
    }

    [Fact]
    public async Task Participant_gets_no_new_event()
    {
        await SignInAsync("admin", Permissions.ManageEvents);
        await ActAsAsync(await App.CreateUserAsync("ben", Permissions.BookResources));

        var page = Render();

        Assert.Empty(page.FindAll("a[href='events/new']"));
    }

    [Fact]
    public async Task Overview_has_no_date_fields()
    {
        await SignInAsync("admin", Permissions.ManageEvents);
        await ActAsAsync(await App.CreateUserAsync("ben", Permissions.BookResources));

        var page = Render();

        Assert.Empty(page.FindAll("[data-testid=filter-from], [data-testid=filter-to]"));
        Assert.Single(page.FindAll("[data-testid=filter-search]"));
    }
}
