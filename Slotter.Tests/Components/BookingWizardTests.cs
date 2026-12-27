using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Components.Pages.Bookings;
using Slotter.OpeningHours;
using Slotter.Tests.OpeningHours;

namespace Slotter.Tests.Components;

/// <summary>Booking "any" of a group and notices of blocked times in the booking wizard (booking-ui).</summary>
public sealed class BookingWizardTests : PageTestContext
{
    private static readonly DateTime Tuesday = Monday.AddDays(1);

    [Fact]
    public async Task Any_of_a_group_offers_the_free_resources_and_books_the_chosen_one()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var group = (await SaveGroupAsync(new ResourceGroup { Name = "Printers" })).Id!.Value;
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

        // One start time per day, at midnight; the duration is asked in days.
        var midnight = Tuesday.ToString("t", CultureInfo.CurrentCulture);
        page.WaitForAssertion(() => Assert.Equal($"{midnight}–{midnight}", page.Find("[data-testid='start-times'] button.mud-button-filled").TextContent.Trim()));
        Assert.Single(page.FindAll("[data-testid='start-times'] button"));
        Assert.Equal("1", Field(page, "Days").GetAttribute("value"));
        Assert.Equal(["1 d", "2 d", "3 d", "7 d"], page.FindAll("[data-testid='duration-chips'] .mud-chip").Select(c => c.TextContent.Trim()));
        page.WaitForAssertion(() => Assert.False(page.FindAll("button").Single(b => b.TextContent.Trim() == "Book").HasAttribute("disabled")));
        await ClickAsync(page, "Book");

        page.WaitForAssertion(() => Assert.NotNull(saved));
        var booking = await DbAsync(db => db.Bookings.SingleAsync(b => b.Id == saved!.Value.Id));
        Assert.Equal((Tuesday, Tuesday.AddDays(1)), (booking.Start, booking.End));
    }

    [Fact]
    public async Task Wiki_links_follow_the_selection_and_are_cleared_for_another_user()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var laser = await ResourceAsync("Laser cutter");
        await ResourceAsync("Prusa MK4");
        Assert.True((await WithAsync<Slotter.Wiki.WikiService, Slotter.Wiki.WikiResult>(s => s.SaveAsync(User, new Slotter.Wiki.WikiPage
        {
            Title = "Laser cutter safety", Content = "<p>Goggles</p>", Audience = Slotter.Wiki.WikiAudience.SignedIn,
            Resources = [new Slotter.Wiki.WikiPageResource { ResourceId = laser }],
        }))).Succeeded);
        var jdoe = await App.CreateUserAsync("jdoe", Permissions.BookResources);
        await SignInAsync("assistant", Permissions.BookResources, Permissions.BookForOthers);

        var page = RenderPage<BookingWizard>();
        page.WaitForElement("[data-testid='book-for-me']");
        await page.InvokeAsync(() => page.Find("[data-testid='book-for-me']").ClickAsync(new MouseEventArgs()));
        page.WaitForElement("[data-testid='resource-chips']");
        await ClickChipAsync(page, "resource-chips", "Laser cutter");
        page.WaitForAssertion(() => Assert.Equal("Laser cutter safety", page.Find("[data-testid='booking-wiki-pages'] a").TextContent.Trim()));
        Assert.Equal("_blank", page.Find("[data-testid='booking-wiki-pages'] a").GetAttribute("target"));

        await page.InvokeAsync(() => page.FindComponent<MudBlazor.MudAutocomplete<BookingPerson>>().Instance.ValueChanged
            .InvokeAsync(new BookingPerson(jdoe.Id, "jdoe", null)));

        page.WaitForAssertion(() => Assert.Empty(page.FindAll("[data-testid='booking-wiki-pages']")));
    }

    /// <summary>Option "Booking type" (required): "On site" without rules, "Lending" with slot length 1 day, end in a later opening window.</summary>
    private async Task<int> BookingTypeAsync()
    {
        var option = new ResourceOption
        {
            Name = "Booking type",
            Values =
            [
                new ResourceOptionValue { Name = "On site" },
                new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440, EndRule = EndRule.EndInLaterOpening },
            ],
        };
        return (await WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User, option))).Id!.Value;
    }

    [Fact]
    public async Task Options_come_before_the_duration_and_lending_books_whole_days()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var bookingType = await BookingTypeAsync();
        var sewing = await ResourceAsync("Sewing machine", r =>
        {
            r.SlotMinutes = 60;
            r.Options = [new ResourceOptionAssignment { OptionId = bookingType, Required = true }];
        });
        await SignInAsync("jdoe", Permissions.BookResources);
        (int Id, bool ForOther)? saved = null;

        var page = RenderPage<BookingWizard>(p => p
            .Add(x => x.PreselectResourceId, sewing)
            .Add(x => x.OnSaved, ((int Id, bool ForOther) result) => saved = result));

        // The required option is asked first; the duration follows once it has a value.
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='booking-options-step']")));
        Assert.Empty(page.FindAll("[data-testid='duration-chips']"));
        await SelectAsync(page, "Booking type", "Lending");
        page.WaitForAssertion(() => Assert.Equal("1", Field(page, "Days").GetAttribute("value")));

        await page.InvokeAsync(() => page.FindComponent<MudBlazor.MudDatePicker>().Instance.DateChanged.InvokeAsync(Tuesday));
        page.WaitForAssertion(() => Assert.Equal(5, page.FindAll("[data-testid='start-times'] button").Count));
        await page.InvokeAsync(() => page.FindAll("[data-testid='start-times'] button")[0].ClickAsync(new MouseEventArgs()));
        page.WaitForAssertion(() => Assert.Equal("Booking type: Lending", page.Find("[data-testid='chosen-value']").TextContent.Trim()));
        Assert.Single(page.FindAll("[data-testid='booking-options']"));
        page.WaitForAssertion(() => Assert.False(page.FindAll("button").Single(b => b.TextContent.Trim() == "Book").HasAttribute("disabled")));
        await ClickAsync(page, "Book");

        page.WaitForAssertion(() => Assert.NotNull(saved));
        var booking = await DbAsync(db => db.Bookings.Include(b => b.Values).SingleAsync(b => b.Id == saved!.Value.Id));
        Assert.Equal((Tuesday.AddHours(13), Tuesday.AddDays(1).AddHours(13)), (booking.Start, booking.End));
    }

    [Fact]
    public async Task Changing_to_a_value_without_rules_returns_to_hours()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var bookingType = await BookingTypeAsync();
        var sewing = await ResourceAsync("Sewing machine", r =>
        {
            r.SlotMinutes = 60;
            r.Options = [new ResourceOptionAssignment { OptionId = bookingType, Required = true }];
        });
        await SignInAsync("jdoe", Permissions.BookResources);

        var page = RenderPage<BookingWizard>(p => p.Add(x => x.PreselectResourceId, sewing));
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='booking-options-step']")));
        await SelectAsync(page, "Booking type", "Lending");
        page.WaitForAssertion(() => Assert.Equal("1", Field(page, "Days").GetAttribute("value")));
        await SelectAsync(page, "Booking type", "On site");
        page.WaitForAssertion(() => Assert.Equal("1", Field(page, "Hours").GetAttribute("value")));
    }

    [Fact]
    public async Task Preselected_interval_is_applied_after_the_value()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var bookingType = await BookingTypeAsync();
        var sewing = await ResourceAsync("Sewing machine", r =>
        {
            r.SlotMinutes = 60;
            r.Options = [new ResourceOptionAssignment { OptionId = bookingType, Required = true }];
        });
        await SignInAsync("jdoe", Permissions.BookResources);

        var page = RenderPage<BookingWizard>(p => p
            .Add(x => x.PreselectResourceId, sewing)
            .Add(x => x.PreselectStart, Tuesday.AddHours(14))
            .Add(x => x.PreselectEnd, Tuesday.AddDays(1).AddHours(14)));
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='booking-options-step']")));
        await SelectAsync(page, "Booking type", "Lending");

        page.WaitForAssertion(() => Assert.NotNull(page.FindAll("[data-testid='start-times'] button").SingleOrDefault(b => b.ClassList.Contains("mud-button-filled"))));
        Assert.Equal("1", Field(page, "Days").GetAttribute("value"));
    }

    /// <summary>"Sewing machine 1" requires "Loan", whose only value has booking rules; it could not be booked after the choice.</summary>
    [Fact]
    public async Task Any_of_a_group_leaves_out_a_resource_that_could_not_be_booked_after_the_choice()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var loan = (await WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User,
            new ResourceOption { Name = "Loan", Values = [new ResourceOptionValue { Name = "Lending", SlotMinutes = 1440 }] }))).Id!.Value;
        var group = (await SaveGroupAsync(new ResourceGroup { Name = "Sewing" })).Id!.Value;
        await ResourceAsync("Sewing machine 1", r =>
        {
            (r.GroupId, r.SlotMinutes) = (group, 60);
            r.Options = [new ResourceOptionAssignment { OptionId = loan, Required = true }];
        });
        await ResourceAsync("Sewing machine 2", r => (r.GroupId, r.SlotMinutes) = (group, 60));
        await SignInAsync("jdoe", Permissions.BookResources);

        var page = RenderPage<BookingWizard>();
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid='group-chips'] .mud-chip")));
        await ClickChipAsync(page, "group-chips", "Sewing");
        await ClickChipAsync(page, "resource-chips", "any");
        page.WaitForAssertion(() => Assert.Equal("1", Field(page, "Hours").GetAttribute("value")));
        Assert.Empty(page.FindAll("[data-testid='booking-options-step']"));

        await page.InvokeAsync(() => page.FindComponent<MudBlazor.MudDatePicker>().Instance.DateChanged.InvokeAsync(Tuesday));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid='start-times'] button")));
        await page.InvokeAsync(() => page.FindAll("[data-testid='start-times'] button")[0].ClickAsync(new MouseEventArgs()));
        page.WaitForAssertion(() => Assert.Equal(["Sewing machine 2"],
            page.FindAll($"[data-testid='choice-{group}'] .mud-chip").Select(c => c.TextContent.Split('·')[0].Trim())));
        page.WaitForAssertion(() => Assert.False(page.FindAll("button").Single(b => b.TextContent.Trim() == "Book").HasAttribute("disabled")));
    }

    [Fact]
    public async Task Any_of_a_group_asks_shared_options_first_and_the_others_after_the_choice()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var bookingType = await BookingTypeAsync();
        var thread = (await WithAsync<ResourceOptionService, ResourceResult>(s => s.SaveAsync(User,
            new ResourceOption { Name = "Thread", Values = [new ResourceOptionValue { Name = "Cotton" }] }))).Id!.Value;
        var group = (await SaveGroupAsync(new ResourceGroup { Name = "Sewing" })).Id!.Value;
        await ResourceAsync("Sewing machine 1", r =>
        {
            (r.GroupId, r.SlotMinutes) = (group, 60);
            r.Options = [new ResourceOptionAssignment { OptionId = bookingType, Required = true }, new ResourceOptionAssignment { OptionId = thread }];
        });
        await ResourceAsync("Sewing machine 2", r =>
        {
            (r.GroupId, r.SlotMinutes) = (group, 60);
            r.Options = [new ResourceOptionAssignment { OptionId = bookingType, Required = true }];
        });
        await SignInAsync("jdoe", Permissions.BookResources);

        var page = RenderPage<BookingWizard>();
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid='group-chips'] .mud-chip")));
        await ClickChipAsync(page, "group-chips", "Sewing");
        await ClickChipAsync(page, "resource-chips", "any");
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='booking-options-step']")));
        Assert.DoesNotContain(page.FindAll("[role='combobox']"), c => c.GetAttribute("aria-label") == "Thread");
        await SelectAsync(page, "Booking type", "Lending");
        page.WaitForAssertion(() => Assert.Equal("1", Field(page, "Days").GetAttribute("value")));

        await page.InvokeAsync(() => page.FindComponent<MudBlazor.MudDatePicker>().Instance.DateChanged.InvokeAsync(Tuesday));
        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll("[data-testid='start-times'] button")));
        await page.InvokeAsync(() => page.FindAll("[data-testid='start-times'] button")[0].ClickAsync(new MouseEventArgs()));
        await ClickChipAsync(page, $"choice-{group}", "Sewing machine 1");
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[role='combobox']"), c => c.GetAttribute("aria-label") == "Thread"));
        page.WaitForAssertion(() => Assert.Contains("Booking type: Lending", page.FindAll("[data-testid='chosen-value']").Select(e => e.TextContent.Trim())));
    }

    [Fact]
    public async Task Notice_of_a_group_resource_that_is_not_chosen_stays_information()
    {
        await SignInAsync("admin", [.. Permissions.All]);
        var group = (await SaveGroupAsync(new ResourceGroup { Name = "Printers" })).Id!.Value;
        var mk4 = await ResourceAsync("Prusa MK4", r => (r.GroupId, r.SlotMinutes) = (group, 60));
        await ResourceAsync("Prusa XL", r => (r.GroupId, r.SlotMinutes) = (group, 60));
        await BlockAsync(mk4, Tuesday.AddHours(13), Tuesday.AddHours(14));
        await SignInAsync("jdoe", Permissions.BookResources);

        var page = RenderPage<BookingWizard>(p => p
            .Add(x => x.PreselectResourceId, mk4)
            .Add(x => x.PreselectStart, Tuesday.AddHours(15))
            .Add(x => x.PreselectEnd, Tuesday.AddHours(16)));
        page.WaitForAssertion(() => Assert.Equal(["info"], Severities(page)));
        await ClickChipAsync(page, "group-chips", "Printers");
        await ClickChipAsync(page, "resource-chips", "any");
        var time = Tuesday.AddHours(13).ToString("t", CultureInfo.CurrentCulture);
        page.WaitForAssertion(() => Assert.Single(page.FindAll("[data-testid='start-times'] button"),
            b => b.TextContent.Trim().StartsWith(time, StringComparison.Ordinal)));
        await page.InvokeAsync(() => page.FindAll("[data-testid='start-times'] button")
            .Single(b => b.TextContent.Trim().StartsWith(time, StringComparison.Ordinal)).ClickAsync(new MouseEventArgs()));

        page.WaitForAssertion(() => Assert.Equal(["Prusa XL"],
            page.FindAll($"[data-testid='choice-{group}'] .mud-chip").Select(c => c.TextContent.Split('·')[0].Trim())));
        Assert.Equal(["info"], Severities(page));
    }

    /// <summary>The blocked time is added while the page is open; changing the month loads it, the selected start stays.</summary>
    [Fact]
    public async Task Notice_of_the_booked_resource_that_overlaps_the_selection_is_a_warning()
    {
        var admin = await SignInAsync("admin", [.. Permissions.All]);
        var laser = await ResourceAsync("Laser cutter", r => r.SlotMinutes = 60);
        await SignInAsync("jdoe", Permissions.BookResources);
        var page = RenderPage<BookingWizard>(p => p
            .Add(x => x.PreselectResourceId, laser)
            .Add(x => x.PreselectStart, Tuesday.AddHours(13))
            .Add(x => x.PreselectEnd, Tuesday.AddHours(14)));
        page.WaitForAssertion(() => Assert.NotNull(page.FindAll("[data-testid='start-times'] button").SingleOrDefault(b => b.ClassList.Contains("mud-button-filled"))));

        await ActAsAsync(admin);
        await BlockAsync(laser, Tuesday.AddHours(13), Tuesday.AddHours(14));
        await BlockAsync(laser, Tuesday.AddDays(1).AddHours(13), Tuesday.AddDays(1).AddHours(14));
        await page.InvokeAsync(() => page.Find(".mud-picker-nav-button-next").Click());
        await page.InvokeAsync(() => page.Find(".mud-picker-nav-button-prev").Click());

        page.WaitForAssertion(() => Assert.Equal(["warning", "info"], Severities(page)));
    }

    private async Task BlockAsync(int resourceId, DateTime start, DateTime end) =>
        Assert.True((await WithAsync<BlockedTimeService, BlockedTimeResult>(s =>
            s.SaveAsync(User, null, null, new BlockedTimeInput([resourceId], start, end, null, "Maintenance")))).Succeeded);

    private static List<string> Severities(IRenderedComponent<BookingWizard> page) =>
        page.FindAll("[data-testid='blocked-note']")
            .Select(n => n.ClassList.Contains("mud-alert-text-warning") ? "warning" : n.ClassList.Contains("mud-alert-text-info") ? "info" : "?")
            .ToList();

    private static Task ClickChipAsync(IRenderedComponent<BookingWizard> page, string testId, string text) =>
        page.InvokeAsync(() => page.FindAll($"[data-testid='{testId}'] .mud-chip")
            .Single(c => c.TextContent.Trim() == text || c.TextContent.Split('·')[0].Trim() == text)
            .ClickAsync(new MouseEventArgs()));
}
