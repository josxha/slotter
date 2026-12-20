using Bunit;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Tests.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.Data;

namespace Slotter.Tests.Components;

/// <summary>Staff change a booking with exact times (booking-ui).</summary>
public sealed class BookingEditPageTests : PageTestContext
{
    private static readonly DateTime Tuesday = Monday.AddDays(1);
    private ApplicationUser _ben = default!;
    private int _laser;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await SignInAsync("admin", [.. Permissions.All]);
        _laser = await ResourceAsync("Laser cutter");
        _ben = await App.CreateUserAsync("ben", Permissions.BookResources);
    }

    private IRenderedComponent<BookingEdit> Render(int id)
    {
        var page = RenderPage<BookingEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement("[role='combobox']");
        return page;
    }

    private Task<Booking> LoadAsync(int id) => DbAsync(db => db.Bookings.SingleAsync(b => b.Id == id));

    private static void WaitUntilPossible(IRenderedComponent<BookingEdit> page) =>
        page.WaitForAssertion(() => Assert.Contains("The booking is possible.", page.Markup));

    [Fact]
    public async Task Back_links_keep_the_calendar_to_return_to()
    {
        var id = await BookAsync(_ben, _laser, Tuesday.AddHours(13), Tuesday.AddHours(14));
        Navigation.NavigateTo($"bookings/{id}/edit?returnUrl=calendar%3Fview%3Dweek");

        var page = Render(id);

        var expected = $"bookings/{id}?returnUrl=calendar%3Fview%3Dweek";
        Assert.Equal(expected, page.Find("a[aria-label='Back']").GetAttribute("href"));
        Assert.Equal(expected, page.FindAll("a").Single(a => a.TextContent.Trim() == "Back").GetAttribute("href"));
    }

    [Fact]
    public async Task New_end_is_saved()
    {
        var id = await BookAsync(_ben, _laser, Tuesday.AddHours(13), Tuesday.AddHours(14));
        var page = Render(id);

        await SelectAsync(page, "End", "15:00");
        WaitUntilPossible(page);
        await ClickAsync(page, "Save changes");

        page.WaitForAssertion(() => Assert.EndsWith($"/bookings/{id}", Navigation.Uri));
        Assert.Equal(Tuesday.AddHours(15), (await LoadAsync(id)).End);
    }

    [Fact]
    public async Task Other_resource_of_a_group_moves_times_to_its_grid()
    {
        var group = (await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, new ResourceGroup { Name = "Printers" }))).Id!.Value;
        var printer = await ResourceAsync("3D printer", r => (r.GroupId, r.SlotMinutes) = (group, 60));
        var id = await BookAsync(_ben, _laser, Tuesday.AddHours(13.5), Tuesday.AddHours(14.5));
        var page = Render(id);

        await SelectAsync(page, "Group", "Printers");
        await SelectAsync(page, "Resource", "3D printer");
        page.WaitForAssertion(() => Assert.DoesNotContain("The booking is possible.", page.Markup));
        await SelectAsync(page, "Start", "14:00");
        WaitUntilPossible(page);
        await ClickAsync(page, "Save changes");

        page.WaitForAssertion(() => Assert.EndsWith($"/bookings/{id}", Navigation.Uri));
        var booking = await LoadAsync(id);
        Assert.Equal((Tuesday.AddHours(14), Tuesday.AddHours(15), printer), (booking.Start, booking.End, booking.ResourceId));
    }

    [Fact]
    public async Task Booked_value_and_resource_without_access_stay_in_the_form()
    {
        var option = await WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User,
            new ResourceOption { Name = "Material", Values = [new ResourceOptionValue { Name = "Wood" }, new ResourceOptionValue { Name = "Acrylic" }] }));
        var optionId = option.Id!.Value;
        var acrylic = await DbAsync(db => db.ResourceOptionValues.Where(v => v.OptionId == optionId && v.Name == "Acrylic").Select(v => v.Id).SingleAsync());
        var cutter = await ResourceAsync("Plasma cutter", r => r.Options.Add(new ResourceOptionAssignment { OptionId = optionId }));
        var request = new BookingRequest(_ben.Id, Tuesday.AddHours(13), Tuesday.AddHours(14), cutter, [acrylic]);
        var id = (await WithAsync<BookingService, BookingResult>(s => s.CreateAsync(AccessControlFixture.Principal(_ben), request))).Id!.Value;
        await DbAsync(db => db.Resources.Where(r => r.Id == cutter).ExecuteUpdateAsync(u => u.SetProperty(r => r.BookableByAll, false)));
        await SignInAsync("staff", [.. Permissions.All.Where(p => p != Permissions.BookWithoutAccess)]);

        var page = Render(id);

        page.WaitForAssertion(() => Assert.Contains("Acrylic", page.Markup));
        Assert.Contains("Plasma cutter", page.Markup);
    }

    [Fact]
    public async Task New_start_date_moves_the_end_date()
    {
        var id = await BookAsync(_ben, _laser, Tuesday.AddHours(13), Tuesday.AddHours(14));
        var page = Render(id);

        await FillAsync(page, "Start date", "01/06/2027");
        WaitUntilPossible(page);
        await ClickAsync(page, "Save changes");

        page.WaitForAssertion(() => Assert.EndsWith($"/bookings/{id}", Navigation.Uri));
        Assert.Equal(Tuesday.AddDays(1).AddHours(13), (await LoadAsync(id)).Start);
    }

    [Fact]
    public async Task Change_made_meanwhile_is_reported()
    {
        var id = await BookAsync(_ben, _laser, Tuesday.AddHours(13), Tuesday.AddHours(14));
        var page = Render(id);
        Clock.Advance(TimeSpan.FromMinutes(1));
        var request = new BookingRequest(_ben.Id, Tuesday.AddHours(13), Tuesday.AddHours(15), _laser, []);
        Assert.True((await WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(User, id, null, request))).Succeeded);

        await SelectAsync(page, "End", "15:30");
        WaitUntilPossible(page);
        await ClickAsync(page, "Save changes");

        page.WaitForAssertion(() => Assert.Contains("Someone else changed the booking in the meantime.", page.Markup));
        Assert.Equal(Tuesday.AddHours(15), (await LoadAsync(id)).End);
    }

    [Fact]
    public async Task Member_cannot_change_own_booking_and_unknown_booking_is_not_found()
    {
        Assert.Contains("not found", RenderPage<BookingEdit>(p => p.Add(x => x.Id, 999)).WaitForElement(".mud-alert").TextContent);

        var id = await BookAsync(_ben, _laser, Tuesday.AddHours(13), Tuesday.AddHours(14));
        await ActAsAsync(_ben);
        var page = RenderPage<BookingEdit>(p => p.Add(x => x.Id, id));
        page.WaitForElement(".mud-alert");
        Assert.Empty(page.FindAll("[role='combobox']"));
    }
}
