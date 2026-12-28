using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Events;
using Slotter.Resources;

namespace Slotter.Tests.Bookings;

/// <summary>Booking horizon and "Ignore booking horizon" (bookings). Clock: Monday 09:00; "Lab" open Monday–Friday 12:00–18:00.</summary>
public sealed class BookingHorizonTests : BookingTestBase
{
    /// <summary>7 days and 4 hours: the latest start is Monday next week 13:00.</summary>
    private const int Horizon = 10_320;

    private static readonly DateTime NextMonday = Monday.AddDays(7);
    private static readonly DateTime NextTuesday = Monday.AddDays(8);

    private Task<int> LaserAsync(int? horizon = Horizon) => CreateResourceAsync("Laser cutter", r => r.BookingHorizonMinutes = horizon);

    private async Task GrantAssistantAsync(params string[] permissions)
    {
        var roles = F.Roles(Scope);
        var role = (await roles.SaveAsync(Admin, null, "Overrides", permissions)).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, role, Assistant.Id)).Succeeded);
    }

    [Fact]
    public async Task Start_beyond_the_horizon_is_rejected_with_the_latest_start()
    {
        await InitAsync();
        var laser = await LaserAsync();

        Assert.True((await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(NextMonday, "13:00"), At(NextMonday, "17:00"), laser))).Succeeded);
        var result = await Bookings.CreateAsync(P(Anna), Request(Anna, At(NextMonday, "13:30"), At(NextMonday, "14:00"), laser));

        var problem = Assert.Single(result.Problems);
        Assert.Equal((BookingProblemCode.BeyondHorizon, "Laser cutter", (DateTime?)At(NextMonday, "13:00"), (int?)Horizon),
            (problem.Code, problem.Resource, problem.From, problem.Count));
        var text = InCulture("en-GB", () => BookingProblemText.Format(L, problem));
        Assert.StartsWith("Laser cutter can be booked at most 172 hours ahead, latest start ", text);
    }

    [Fact]
    public async Task Without_horizon_any_future_start_is_allowed()
    {
        await InitAsync();
        var laser = await LaserAsync(null);

        Assert.True((await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday.AddDays(364), "13:00"), At(Monday.AddDays(364), "14:00"), laser))).Succeeded);
    }

    [Fact]
    public async Task Ignore_booking_horizon_saves_with_a_warning_and_book_for_others_alone_does_not()
    {
        await InitAsync();
        var laser = await LaserAsync();

        var forOther = await Bookings.CreateAsync(P(Assistant), Request(Jdoe, At(NextTuesday, "13:00"), At(NextTuesday, "14:00"), laser));
        Assert.Equal(BookingProblemCode.BeyondHorizon, Assert.Single(forOther.Problems).Code);

        await GrantAssistantAsync(Permissions.IgnoreBookingHorizon);
        var result = await Bookings.CreateAsync(P(Assistant), Request(Jdoe, At(NextTuesday, "13:00"), At(NextTuesday, "14:00"), laser));
        Assert.True(result.Succeeded);
        Assert.Equal(BookingProblemCode.BeyondHorizon, Assert.Single(result.Warnings).Code);
        Assert.True((await Bookings.CreateAsync(Admin, Request(AdminUser, At(NextTuesday, "15:00"), At(NextTuesday, "16:00"), laser))).Succeeded);
    }

    [Fact]
    public async Task A_change_keeps_an_unchanged_start_beyond_a_shortened_horizon()
    {
        await InitAsync();
        var laser = await LaserAsync(null);
        var id = await BookAsync(Jdoe, At(NextTuesday, "13:00"), At(NextTuesday, "14:00"), laser);
        var resource = (await Resources.GetAsync(laser))!;
        resource.BookingHorizonMinutes = 1440;
        Assert.True((await Resources.SaveAsync(Admin, resource)).Succeeded);

        Assert.True((await ChangeAsync(Assistant, id, Request(Jdoe, At(NextTuesday, "13:00"), At(NextTuesday, "15:00"), laser))).Succeeded);
        var moved = await ChangeAsync(Assistant, id, Request(Jdoe, At(NextTuesday, "14:00"), At(NextTuesday, "15:00"), laser));
        Assert.Equal(BookingProblemCode.BeyondHorizon, Assert.Single(moved.Problems).Code);
    }

    [Fact]
    public async Task Events_are_not_limited_by_the_horizon()
    {
        await InitAsync();
        var laser = await LaserAsync(1440);

        var result = await Scope.ServiceProvider.GetRequiredService<EventService>().SaveAsync(Admin, null, null,
            new EventInput("Introduction", null, At(NextTuesday, "13:00"), At(NextTuesday, "14:00"), null, null, Ben.Id,
                [new(laser, EventResourceMode.Use, null)]), null);

        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [Fact]
    public async Task Free_starts_end_at_the_horizon_unless_ignored()
    {
        await InitAsync();
        var laser = await LaserAsync();

        var starts = (await Bookings.GetFreeStartsAsync(P(Jdoe), [laser], 60, NextMonday, NextTuesday));
        Assert.Equal(At(NextMonday, "13:00"), starts[NextMonday].Max());
        Assert.Empty(starts[NextTuesday]);

        await GrantAssistantAsync(Permissions.IgnoreBookingHorizon);
        Assert.NotEmpty((await Bookings.GetFreeStartsAsync(P(Assistant), [laser], 60, NextTuesday, NextTuesday))[NextTuesday]);
    }

    [Fact]
    public async Task Any_of_a_group_uses_the_longest_horizon()
    {
        await InitAsync();
        var laser = await LaserAsync(1440);
        var engraver = await CreateResourceAsync("Engraver", r => r.BookingHorizonMinutes = Horizon);

        var starts = (await Bookings.GetFreeStartsAsync(P(Jdoe), [laser, engraver], 60, NextMonday, NextMonday))[NextMonday];

        Assert.Equal(At(NextMonday, "13:00"), starts.Max());
        Assert.Equal(["Engraver"], (await Bookings.GetFreeResourcesAsync(P(Jdoe), [laser, engraver], At(NextMonday, "13:00"), At(NextMonday, "14:00")))
            .Select(r => r.Name));
    }

    [Fact]
    public async Task Calendar_selection_starts_within_the_horizon_and_may_end_beyond_it()
    {
        await InitAsync();
        await LaserAsync();
        var calendar = Scope.ServiceProvider.GetRequiredService<BookingCalendarService>();

        var resource = Assert.Single((await calendar.GetDayAsync(P(Jdoe), NextMonday, [])).Resources);
        var last = resource.Slots.ToList().IndexOf(At(NextMonday, "13:00"));
        Assert.Equal(At(NextMonday, "13:00"), resource.LatestStart);
        Assert.True(resource.CanStartAt(last));
        Assert.False(resource.CanStartAt(last + 1));
        Assert.True(resource.FreeSlots[last + 1]); // free, only not a start
        Assert.Equal((At(NextMonday, "13:00"), At(NextMonday, "14:00")), CalendarLayout.Selection(resource, last, last + 1));
        Assert.Null(CalendarLayout.Selection(resource, last + 1, last + 2));

        await GrantAssistantAsync(Permissions.IgnoreBookingHorizon);
        var ignoring = Assert.Single((await calendar.GetDayAsync(P(Assistant), NextMonday, [])).Resources);
        Assert.Null(ignoring.LatestStart);
        Assert.NotNull(CalendarLayout.Selection(ignoring, last + 1, last + 2));
    }

    private IStringLocalizer<AppStrings> L => Scope.ServiceProvider.GetRequiredService<IStringLocalizer<AppStrings>>();

    private static string InCulture(string name, Func<string> format)
    {
        var (culture, ui) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo(name);
            return format();
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (culture, ui);
        }
    }
}
