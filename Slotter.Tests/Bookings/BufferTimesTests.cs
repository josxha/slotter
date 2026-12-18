using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Resources;

namespace Slotter.Tests.Bookings;

/// <summary>Buffers between bookings and the override permissions. Clock: Monday 09:00; "Lab" open Monday–Friday 12:00–18:00.</summary>
public sealed class BufferTimesTests : BookingTestBase
{
    private async Task GrantAssistantAsync(params string[] permissions)
    {
        var roles = F.Roles(Scope);
        var role = (await roles.SaveAsync(Admin, null, "Overrides", permissions)).Id!;
        Assert.True((await roles.AddMemberAsync(Admin, role, Assistant.Id)).Succeeded);
    }

    private Task<int> LaserAsync(int before = 0, int after = 30, int instances = 1) =>
        CreateResourceAsync("Laser cutter", r =>
        {
            r.BufferBeforeMinutes = before;
            r.BufferAfterMinutes = after;
            r.Instances = instances;
        });

    [Fact]
    public async Task Booking_in_the_buffer_after_is_rejected_with_the_buffer_end()
    {
        await InitAsync();
        var laser = await LaserAsync();
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var result = await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "14:00"), At(Monday, "15:00"), laser));

        var problem = Assert.Single(result.Problems);
        Assert.Equal((BookingProblemCode.BufferConflict, "Laser cutter", At(Monday, "13:00"), At(Monday, "14:00"), At(Monday, "14:30")),
            (problem.Code, problem.Resource, problem.From, problem.To, problem.Until));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public async Task Buffers_do_not_add_up_and_leave_other_instances_free()
    {
        await InitAsync();
        var laser = await LaserAsync(before: 30, after: 30);
        var printer = await CreateResourceAsync("Prusa MK4", r => (r.BufferAfterMinutes, r.Instances) = (30, 2));
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer);

        Assert.True((await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "14:30"), At(Monday, "15:30"), laser))).Succeeded);
        Assert.True((await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "14:00"), At(Monday, "15:00"), printer))).Succeeded);
    }

    [Fact]
    public async Task Ignore_buffer_times_saves_with_a_warning_but_an_overlap_is_still_rejected()
    {
        await InitAsync();
        await GrantAssistantAsync(Permissions.IgnoreBufferTimes);
        var laser = await LaserAsync();
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var overlap = await Bookings.CreateAsync(P(Assistant), Request(Assistant, At(Monday, "13:30"), At(Monday, "14:30"), laser));
        Assert.Equal(BookingProblemCode.Conflict, Assert.Single(overlap.Problems).Code);

        var result = await Bookings.CreateAsync(P(Assistant), Request(Assistant, At(Monday, "14:00"), At(Monday, "15:00"), laser));
        Assert.True(result.Succeeded);
        Assert.Equal(BookingProblemCode.BufferConflict, Assert.Single(result.Warnings).Code);
    }

    [Fact]
    public async Task Ignore_minimum_duration_saves_with_a_warning()
    {
        await InitAsync();
        await GrantAssistantAsync(Permissions.IgnoreMinimumDuration);
        var machine = await CreateResourceAsync("Embroidery machine", r => r.MinDurationMinutes = 120);

        var rejected = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), machine));
        Assert.Equal(BookingViolation.ShorterThanMinimum, Assert.Single(rejected.Problems).Issue!.Violation);

        var result = await Bookings.CreateAsync(P(Assistant), Request(Assistant, At(Monday, "13:00"), At(Monday, "14:00"), machine));
        Assert.True(result.Succeeded);
        var warning = Assert.Single(result.Warnings);
        Assert.Equal((BookingProblemCode.ResourceRule, BookingViolation.ShorterThanMinimum), (warning.Code, warning.Issue!.Violation));
    }

    [Fact]
    public async Task Check_reports_warnings_without_problems()
    {
        await InitAsync();
        await GrantAssistantAsync(Permissions.IgnoreBufferTimes);
        var laser = await LaserAsync();
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var check = await Bookings.CheckAsync(P(Assistant), Request(Assistant, At(Monday, "14:00"), At(Monday, "15:00"), laser));

        Assert.True(check.Succeeded);
        Assert.Equal(BookingProblemCode.BufferConflict, Assert.Single(check.Warnings).Code);
    }

    [Fact]
    public async Task Free_starts_skip_buffers_unless_ignored()
    {
        await InitAsync();
        var laser = await LaserAsync();
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var starts = (await Bookings.GetFreeStartsAsync(P(Anna), [[laser]], 60, Monday, Monday))[Monday];
        Assert.DoesNotContain(At(Monday, "14:00"), starts);
        Assert.Contains(At(Monday, "14:30"), starts);

        await GrantAssistantAsync(Permissions.IgnoreBufferTimes);
        Assert.Contains(At(Monday, "14:00"), (await Bookings.GetFreeStartsAsync(P(Assistant), [[laser]], 60, Monday, Monday))[Monday]);
    }

    [Fact]
    public async Task Free_starts_offer_shorter_durations_to_holders_of_ignore_minimum_duration()
    {
        await InitAsync();
        var machine = await CreateResourceAsync("Embroidery machine", r => r.MinDurationMinutes = 120);

        Assert.Empty((await Bookings.GetFreeStartsAsync(P(Assistant), [[machine]], 60, Monday, Monday))[Monday]);
        await GrantAssistantAsync(Permissions.IgnoreMinimumDuration);
        Assert.Contains(At(Monday, "13:00"), (await Bookings.GetFreeStartsAsync(P(Assistant), [[machine]], 60, Monday, Monday))[Monday]);
    }

    [Fact]
    public async Task Calendar_marks_buffers_and_keeps_slots_in_them_busy()
    {
        await InitAsync();
        var laser = await LaserAsync();
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        var day = await Scope.ServiceProvider.GetRequiredService<BookingCalendarService>().GetDayAsync(P(Anna), Monday, []);

        var resource = Assert.Single(day.Resources);
        var entry = Assert.Single(resource.Rows.SelectMany(r => r));
        Assert.Equal((At(Monday, "13:00"), At(Monday, "14:30")), (entry.BufferFrom, entry.BufferTo));
        Assert.False(resource.FreeSlots[resource.Slots.ToList().IndexOf(At(Monday, "14:00"))]);
        Assert.True(resource.FreeSlots[resource.Slots.ToList().IndexOf(At(Monday, "14:30"))]);
    }

    [Fact]
    public async Task Changed_buffers_are_saved_and_copied()
    {
        await InitAsync();
        var laser = await LaserAsync(before: 30, after: 60);

        var saved = (await Resources.GetAsync(laser))!;
        Assert.Equal((30, 60), (saved.BufferBeforeMinutes, saved.BufferAfterMinutes));
        var copy = saved.CopyAsNew("Laser cutter 2");
        Assert.Equal((30, 60), (copy.BufferBeforeMinutes, copy.BufferAfterMinutes));
    }

    [Fact]
    public async Task Booking_in_the_buffer_before_names_its_start()
    {
        await InitAsync();
        var laser = await LaserAsync(before: 30, after: 0);
        await BookAsync(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), laser);

        var result = await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "14:00"), At(Monday, "15:00"), laser));

        var problem = Assert.Single(result.Problems);
        Assert.Equal((BookingProblemCode.BufferConflict, At(Monday, "15:00"), At(Monday, "16:00"), (DateTime?)null, (DateTime?)At(Monday, "14:30")),
            (problem.Code, problem.From, problem.To, problem.Until, problem.BufferFrom));
        Assert.Equal("Laser cutter is already booked 15:00–16:00 (with buffer from 14:30).",
            InCulture("en-GB", () => BookingProblemText.Format(L, problem)));
    }

    [Fact]
    public async Task A_booking_in_a_buffer_set_later_stays_changeable_without_moving()
    {
        await InitAsync();
        var laser = await LaserAsync(after: 0);
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        var later = await BookAsync(Anna, At(Monday, "14:00"), At(Monday, "15:00"), laser);
        var resource = (await Resources.GetAsync(laser))!;
        resource.BufferAfterMinutes = 30;
        Assert.True((await Resources.SaveAsync(Admin, resource)).Succeeded);

        var noteOnly = await ChangeAsync(Assistant, later, Request(Anna, At(Monday, "14:00"), At(Monday, "15:00"), laser) with { Note = "Bring goggles" });
        Assert.True(noteOnly.Succeeded, string.Join(", ", noteOnly.Problems));

        var moved = await ChangeAsync(Assistant, later, Request(Anna, At(Monday, "14:00"), At(Monday, "15:30"), laser));
        Assert.Equal(BookingProblemCode.BufferConflict, Assert.Single(moved.Problems).Code);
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
