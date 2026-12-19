using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.OpeningHours;
using Slotter.Tests.OpeningHours;

namespace Slotter.Tests.Components;

/// <summary>Booking "any" of a group in the booking wizard (booking-ui).</summary>
public sealed class BookingWizardTests : PageTestContext
{
    private static readonly DateTime Tuesday = Monday.AddDays(1);

    [Fact]
    public async Task Any_of_a_group_offers_the_free_resources_and_books_the_chosen_one()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var group = (await WithAsync<ResourceGroupService, ResourceResult>(s => s.SaveAsync(User, new ResourceGroup { Name = "Printers" }))).Id!.Value;
        var mk4 = await ResourceAsync("Prusa MK4", r => (r.GroupId, r.SlotMinutes) = (group, 60));
        var xl = await ResourceAsync("Prusa XL", r => (r.GroupId, r.SlotMinutes, r.Price, r.PriceUnit) = (group, 60, 24m, PriceUnit.Day));
        await SignInAsync("jdoe", Permissions.BookResources);
        (int Id, bool ForOther)? saved = null;

        var page = RenderPage<BookingWizard>(p => p
            .Add(x => x.PreselectResourceId, mk4)
            .Add(x => x.PreselectStart, Tuesday.AddHours(13))
            .Add(x => x.PreselectEnd, Tuesday.AddHours(14))
            .Add(x => x.OnSaved, ((int Id, bool ForOther) result) => saved = result));
        page.WaitForAssertion(() => Assert.NotNull(page.FindAll("[data-testid='start-times'] button").SingleOrDefault(b => b.ClassList.Contains("mud-button-filled"))));

        await ClickChipAsync(page, "group-chips", "Printers");
        await ClickChipAsync(page, "resource-chips", "any");
        page.WaitForAssertion(() => Assert.Equal(["Prusa MK4", "Prusa XL"],
            page.FindAll($"[data-testid='choice-{group}'] .mud-chip").Select(c => c.TextContent.Split('·')[0].Trim())));
        Assert.Contains(page.FindAll($"[data-testid='choice-{group}'] .mud-chip"), c => c.TextContent.Trim() == "Prusa XL · €24.00 / day");
        await ClickChipAsync(page, $"choice-{group}", "Prusa XL");
        page.WaitForAssertion(() => Assert.Contains(page.FindAll("td"), td => td.TextContent.Trim() == "€24.00 / day"));
        Assert.Contains(page.FindAll("td"), td => td.TextContent.Trim() == "€1.00");
        page.WaitForAssertion(() => Assert.False(page.FindAll("button").Single(b => b.TextContent.Trim() == "Book").HasAttribute("disabled")));
        await ClickAsync(page, "Book");

        page.WaitForAssertion(() => Assert.NotNull(saved));
        var booking = await DbAsync(db => db.Bookings.SingleAsync(b => b.Id == saved!.Value.Id));
        Assert.Equal((xl, Tuesday.AddHours(13), Tuesday.AddHours(14)), (booking.ResourceId, booking.Start, booking.End));
    }

    [Fact]
    public async Task Day_slot_offers_midnight_and_books_whole_days()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var allDay = (await WithAsync<OpeningHoursService, OpeningHoursResult>(s => s.SaveAsync(User,
            new OpeningHoursSchedule { Name = "All day" }.OpenWeekdays(DayOfWeek.Sunday, DayOfWeek.Saturday, "00:00", "24:00")))).Id!.Value;
        var sewing = await ResourceAsync("Sewing machine", r => (r.SlotMinutes, r.DefaultScheduleId) = (1440, allDay));
        await SignInAsync("jdoe", Permissions.BookResources);
        (int Id, bool ForOther)? saved = null;

        var page = RenderPage<BookingWizard>(p => p
            .Add(x => x.PreselectResourceId, sewing)
            .Add(x => x.PreselectStart, Tuesday)
            .Add(x => x.PreselectEnd, Tuesday.AddDays(1))
            .Add(x => x.OnSaved, ((int Id, bool ForOther) result) => saved = result));

        // One start time per day, at midnight; the quick choices of 1 to 4 hours do not fit the grid.
        var midnight = Tuesday.ToString("t", CultureInfo.CurrentCulture);
        page.WaitForAssertion(() => Assert.Equal($"{midnight}–{midnight}", page.Find("[data-testid='start-times'] button.mud-button-filled").TextContent.Trim()));
        Assert.Single(page.FindAll("[data-testid='start-times'] button"));
        Assert.Equal("24", Field(page, "Hours").GetAttribute("value"));
        Assert.Empty(page.FindAll("[data-testid='duration-chips'] .mud-chip"));
        page.WaitForAssertion(() => Assert.False(page.FindAll("button").Single(b => b.TextContent.Trim() == "Book").HasAttribute("disabled")));
        await ClickAsync(page, "Book");

        page.WaitForAssertion(() => Assert.NotNull(saved));
        var booking = await DbAsync(db => db.Bookings.SingleAsync(b => b.Id == saved!.Value.Id));
        Assert.Equal((Tuesday, Tuesday.AddDays(1)), (booking.Start, booking.End));
    }

    private static Task ClickChipAsync(IRenderedComponent<BookingWizard> page, string testId, string text) =>
        page.InvokeAsync(() => page.FindAll($"[data-testid='{testId}'] .mud-chip")
            .Single(c => c.TextContent.Trim() == text || c.TextContent.Split('·')[0].Trim() == text)
            .ClickAsync(new MouseEventArgs()));
}
