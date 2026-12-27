using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Slotter.Authorization;
using Slotter.Components.Pages.Bookings;

namespace Slotter.Tests.Components;

/// <summary>The resource filter of the booking calendar (<see cref="Slotter.Components.Shared.SearchMultiSelect"/>).</summary>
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

    private static AngleSharp.Dom.IElement ResourceField(IRenderedComponent<BookingCalendar> page) => Field(page, "Resources");

    private async Task OpenAsync(IRenderedComponent<BookingCalendar> page)
    {
        await page.InvokeAsync(() => ResourceField(page).ClickAsync(new MouseEventArgs()));
        Popovers!.WaitForAssertion(() => Assert.NotEmpty(Popovers!.FindAll(".mud-popover-open label.mud-checkbox")));
    }

    private async Task TickAsync(IRenderedComponent<BookingCalendar> page, string resource)
    {
        await OpenAsync(page);
        var box = Popovers!.FindAll(".mud-popover-open label.mud-checkbox").Single(l => l.TextContent.Trim() == resource).QuerySelector("input")!;
        await Popovers!.InvokeAsync(() => box.ChangeAsync(new ChangeEventArgs { Value = box.HasAttribute("checked") ? false : true }));
    }

    private Task SearchAsync(string text) =>
        Popovers!.InvokeAsync(() => Popovers!.Find(".mud-popover-open input[placeholder='Search resources']")
            .InputAsync(new ChangeEventArgs { Value = text }));

    private List<string> ListedResources() =>
        Popovers!.FindAll(".mud-popover-open label.mud-checkbox").Select(i => i.TextContent.Trim()).ToList();

    [Fact]
    public async Task Ticking_a_resource_adds_it_to_the_filter_and_shows_it_in_the_field()
    {
        var page = Render();

        await TickAsync(page, "Prusa XL");

        page.WaitForAssertion(() => Assert.EndsWith($"resource={_xl}", Navigation.Uri));
        page.WaitForAssertion(() => Assert.Equal("Prusa XL", ResourceField(page).GetAttribute("value")));
    }

    [Fact]
    public async Task Unticking_a_resource_removes_it_from_the_filter()
    {
        var page = Render($"&resource={_xl}&resource={_laser}");
        page.WaitForAssertion(() => Assert.Equal("Laser cutter, Prusa XL", ResourceField(page).GetAttribute("value")));

        await TickAsync(page, "Prusa XL");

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

        var box = Popovers!.Find(".mud-popover-open label.mud-checkbox input");
        await Popovers!.InvokeAsync(() => box.ChangeAsync(new ChangeEventArgs { Value = true }));

        page.WaitForAssertion(() => Assert.EndsWith($"resource={_laser}&resource={_xl}", Navigation.Uri));
        Popovers!.WaitForAssertion(() => Assert.True(Popovers!.Find(".mud-popover-open label.mud-checkbox input").HasAttribute("checked")));
    }

    [Fact]
    public async Task Arrow_opens_the_list_when_nothing_is_selected()
    {
        var page = Render();

        await page.InvokeAsync(() => ResourceField(page).Closest(".mud-input")!.QuerySelector(".mud-input-adornment-end button")!
            .ClickAsync(new MouseEventArgs()));

        Popovers!.WaitForAssertion(() => Assert.NotEmpty(Popovers!.FindAll(".mud-popover-open label.mud-checkbox")));
    }

    [Fact]
    public async Task Click_outside_closes_the_list()
    {
        var page = Render();
        await OpenAsync(page);

        await Popovers!.InvokeAsync(() => Popovers!.Find(".mud-overlay").ClickAsync(new MouseEventArgs()));

        Popovers!.WaitForAssertion(() => Assert.Empty(Popovers!.FindAll(".mud-popover-open label.mud-checkbox")));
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
        await Popovers!.InvokeAsync(() => Popovers!.Find(".mud-popover-open input[placeholder='Search resources']")
            .KeyDownAsync(new KeyboardEventArgs { Key = "Escape" }));
        Popovers!.WaitForAssertion(() => Assert.Empty(Popovers!.FindAll(".mud-popover-open label.mud-checkbox")));

        await OpenAsync(page);

        Assert.Equal(["Laser cutter", "Prusa MK4", "Prusa XL"], ListedResources());
    }

    [Fact]
    public async Task Clearing_removes_every_resource_from_the_filter()
    {
        var page = Render($"&resource={_mk4}&resource={_xl}");

        await page.InvokeAsync(() => page.Find("button[aria-label='Clear resources']").ClickAsync(new MouseEventArgs()));

        page.WaitForAssertion(() => Assert.DoesNotContain("resource=", Navigation.Uri));
    }

    [Fact]
    public async Task Search_without_match_says_so()
    {
        var page = Render();
        await OpenAsync(page);

        await SearchAsync("drill");

        Popovers!.WaitForAssertion(() => Assert.Contains("No matching resources", Popovers!.Find(".mud-popover-open").TextContent));
        Assert.Empty(ListedResources());
    }

    [Fact]
    public async Task Field_text_follows_the_list_order()
    {
        var page = Render($"&resource={_xl}&resource={_laser}");

        await TickAsync(page, "Prusa MK4");

        page.WaitForAssertion(() => Assert.Equal("Laser cutter, Prusa MK4, Prusa XL", ResourceField(page).GetAttribute("value")));
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData("ArrowDown")]
    [InlineData(" ")]
    public async Task Keyboard_opens_the_list_and_Escape_closes_it(string key)
    {
        var page = Render();

        await page.InvokeAsync(() => ResourceField(page).KeyDownAsync(new KeyboardEventArgs { Key = key }));
        Popovers!.WaitForAssertion(() => Assert.NotEmpty(Popovers!.FindAll(".mud-popover-open label.mud-checkbox")));
        await Popovers!.InvokeAsync(() => Popovers!.Find(".mud-popover-open input[placeholder='Search resources']")
            .KeyDownAsync(new KeyboardEventArgs { Key = "Escape" }));

        Popovers!.WaitForAssertion(() => Assert.Empty(Popovers!.FindAll(".mud-popover-open label.mud-checkbox")));
    }

    [Fact]
    public void Deleted_resources_in_the_url_are_not_shown_in_the_field()
    {
        var page = Render($"&resource=999999&resource={_xl}");

        page.WaitForAssertion(() => Assert.Equal("Prusa XL", ResourceField(page).GetAttribute("value")));
    }
}
