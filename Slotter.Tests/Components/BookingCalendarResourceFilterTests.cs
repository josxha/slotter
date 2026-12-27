using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Slotter.Authorization;
using Slotter.Components.Pages.Bookings;

namespace Slotter.Tests.Components;

/// <summary>The resource filter of the booking calendar: one multi-select field with a search box in its list.</summary>
public sealed class BookingCalendarResourceFilterTests : PageTestContext
{
    /// <summary>The first load of the calendar can take longer than bUnit's default wait.</summary>
    private static readonly TimeSpan Load = TimeSpan.FromSeconds(30);

    private int _mk4;
    private int _xl;
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        _mk4 = await ResourceAsync("Prusa MK4");
        _xl = await ResourceAsync("Prusa XL");
        _laser = await ResourceAsync("Laser cutter");
    }

    private IRenderedComponent<BookingCalendar> Render(string query = "")
    {
        Navigation.NavigateTo($"calendar?view=day&date={Monday:yyyy-MM-dd}{query}");
        var page = RenderPage<BookingCalendar>();
        page.WaitForElement(".cal", Load);
        return page;
    }

    private AngleSharp.Dom.IElement ResourceField(IRenderedComponent<BookingCalendar> page) =>
        page.FindAll("[role='combobox']").Single(i => i.GetAttribute("aria-label") == "Resources");

    private async Task OpenAsync(IRenderedComponent<BookingCalendar> page)
    {
        await page.InvokeAsync(() => ResourceField(page).Closest(".mud-input-control")!.MouseDownAsync(new MouseEventArgs()));
        Popovers!.WaitForAssertion(() => Assert.NotEmpty(Popovers.FindAll(".mud-popover-open .mud-list-item")));
    }

    private Task SearchAsync(string text) =>
        Popovers!.InvokeAsync(() => Popovers.Find(".mud-popover-open input[placeholder='Search resources']")
            .InputAsync(new ChangeEventArgs { Value = text }));

    private List<string> ListedResources() =>
        Popovers!.FindAll(".mud-popover-open .mud-list-item").Select(i => i.TextContent.Trim()).ToList();

    [Fact]
    public async Task Ticking_a_resource_adds_it_to_the_filter_and_shows_it_in_the_field()
    {
        var page = Render();

        await SelectAsync(page, "Resources", "Prusa XL");

        page.WaitForAssertion(() => Assert.EndsWith($"resource={_xl}", Navigation.Uri));
        page.WaitForAssertion(() => Assert.Equal("Prusa XL", ResourceField(page).GetAttribute("value")));
    }

    [Fact]
    public async Task Unticking_a_resource_removes_it_from_the_filter()
    {
        var page = Render($"&resource={_xl}&resource={_laser}");
        page.WaitForAssertion(() => Assert.Equal("Prusa XL, Laser cutter", ResourceField(page).GetAttribute("value")));

        await SelectAsync(page, "Resources", "Prusa XL");

        page.WaitForAssertion(() => Assert.EndsWith($"resource={_laser}", Navigation.Uri));
    }

    [Fact]
    public async Task Search_narrows_the_list()
    {
        var page = Render();
        await OpenAsync(page);
        Assert.Equal(["Laser cutter", "Prusa MK4", "Prusa XL"], ListedResources());

        await SearchAsync("prusa x");

        Popovers!.WaitForAssertion(() => Assert.Equal(["Prusa XL"], ListedResources()));
    }

    [Fact]
    public async Task Resources_hidden_by_the_search_stay_selected()
    {
        var page = Render($"&resource={_laser}");
        await OpenAsync(page);
        await SearchAsync("prusa x");
        Popovers!.WaitForAssertion(() => Assert.Equal(["Prusa XL"], ListedResources()));

        await Popovers.InvokeAsync(() => Popovers.Find(".mud-popover-open .mud-list-item").ClickAsync(new MouseEventArgs()));

        page.WaitForAssertion(() => Assert.EndsWith($"resource={_laser}&resource={_xl}", Navigation.Uri));
    }

    [Fact]
    public void Search_field_is_only_in_the_open_list()
    {
        var page = Render();

        Assert.Empty(page.FindAll("input[placeholder='Search resources']"));
        Assert.Empty(Popovers!.FindAll("input[placeholder='Search resources']"));
    }

    [Fact]
    public async Task Reopened_list_starts_without_search()
    {
        var page = Render();
        await OpenAsync(page);
        await SearchAsync("laser");
        Popovers!.WaitForAssertion(() => Assert.Equal(["Laser cutter"], ListedResources()));
        await Popovers.InvokeAsync(() => Popovers.Find(".mud-overlay").ClickAsync(new MouseEventArgs()));
        Popovers.WaitForAssertion(() => Assert.Empty(Popovers.FindAll(".mud-popover-open .mud-list-item")));

        await OpenAsync(page);

        Assert.Equal(["Laser cutter", "Prusa MK4", "Prusa XL"], ListedResources());
    }

    [Fact]
    public async Task Clearing_removes_every_resource_from_the_filter()
    {
        var page = Render($"&resource={_mk4}&resource={_xl}");

        await page.InvokeAsync(() => page.Find("[data-testid='calendar-resources']").Closest(".mud-input-control")!
            .QuerySelector(".mud-input-clear-button")!.ClickAsync(new MouseEventArgs()));

        page.WaitForAssertion(() => Assert.DoesNotContain("resource=", Navigation.Uri));
    }

    [Fact]
    public void Deleted_resources_in_the_url_are_not_shown_in_the_field()
    {
        var page = Render($"&resource=999999&resource={_xl}");

        page.WaitForAssertion(() => Assert.Equal("Prusa XL", ResourceField(page).GetAttribute("value")));
    }
}
