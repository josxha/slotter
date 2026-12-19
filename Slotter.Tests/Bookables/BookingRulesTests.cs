using Slotter.Bookables;
using Slotter.OpeningHours;
using static Slotter.Tests.OpeningHours.ScheduleBuilder;

namespace Slotter.Tests.Bookables;

public class BookingRulesTests
{
    // 2027-01-04 is a Monday.
    private static readonly DateTime Monday = new(2027, 1, 4);

    private static readonly OpeningHoursSchedule Lab = Schedule("Lab", 1)
        .OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "12:00", "18:00");

    private static readonly OpeningHoursSchedule Staff = Schedule("Staff", 2)
        .OpenWeekdays(DayOfWeek.Monday, DayOfWeek.Friday, "08:00", "20:00");

    private static readonly Dictionary<int, OpeningHoursSchedule> Schedules = new() { [1] = Lab, [2] = Staff };

    private static Resource Laser()
    {
        var r = ResourceRulesTests.Valid();
        r.Id = 1;
        r.DefaultScheduleId = Lab.Id;
        r.BookableByAll = false;
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        return r;
    }

    /// <summary>"Material" (required) with PLA (all), Resin (role "resin", replaces); "Finish" with Sanding (adds).</summary>
    private static Resource Printer()
    {
        var r = Laser();
        var material = new ResourceOption
        {
            Id = 10,
            Name = "Material",
            Values =
            [
                new ResourceOptionValue { Id = 11, OptionId = 10, Name = "PLA", PricePerHour = 0.50m },
                new ResourceOptionValue
                {
                    Id = 12, OptionId = 10, Name = "Resin", PricePerHour = 3m, PriceMode = PriceMode.Replaces, UsableByAll = false,
                    Roles = [new ResourceOptionValueRole { ValueId = 12, RoleId = "resin" }],
                },
            ],
        };
        var finish = new ResourceOption
        {
            Id = 20,
            Name = "Finish",
            Values = [new ResourceOptionValue { Id = 21, OptionId = 20, Name = "Sanding", PricePerHour = 0.20m }],
        };
        r.Options.Add(new ResourceOptionAssignment { OptionId = 10, Option = material, Required = true });
        r.Options.Add(new ResourceOptionAssignment { OptionId = 20, Option = finish });
        return r;
    }

    /// <summary>A user who may book themselves ("book resources").</summary>
    private static BookingParty User(string id, params string[] roles) => new(id, roles.ToHashSet(), false, MayBookSelf: true);

    private static BookingParty StaffUser(bool withoutAccess = false) =>
        new("staff", new HashSet<string>(), false, MayBookForOthers: true, MayBookWithoutAccess: withoutAccess);

    private static readonly BookingParty Admin = new("admin", new HashSet<string>(), true);

    private static DateTime At(string hhmm, int days = 0) => Monday.AddDays(days).AddMinutes(M(hhmm));

    private static List<BookingViolation> Check(Resource r, BookingParty booker, BookingParty target, string start, string end, params int[] values) =>
        Issues(r, booker, target, start, end, values).Select(i => i.Violation).ToList();

    private static List<BookingIssue> Issues(Resource r, BookingParty booker, BookingParty target, string start, string end, params int[] values) =>
        BookingRules.Check(r, booker, target, At(start), At(end), values, Schedules);

    [Fact]
    public void Role_holder_with_book_resources_may_book()
    {
        var anna = User("anna", "laser");
        Assert.Empty(Check(Laser(), anna, anna, "13:00", "14:00"));
    }

    [Fact]
    public void User_without_role_has_no_access()
    {
        var ben = User("ben");
        Assert.Equal([BookingViolation.NoAccess], Check(Laser(), ben, ben, "13:00", "14:00"));
    }

    [Fact]
    public void Bookable_by_all_gives_access_to_everyone()
    {
        var r = Laser();
        r.BookableByAll = true;
        var ben = User("ben");
        Assert.Empty(Check(r, ben, ben, "13:00", "14:00"));
    }

    [Fact]
    public void Administrator_always_has_access_and_may_book_self()
    {
        Assert.Empty(Check(Laser(), Admin, Admin, "13:00", "14:00"));
    }

    [Fact]
    public void Self_booking_needs_book_resources()
    {
        var jdoe = new BookingParty("jdoe", new HashSet<string> { "laser" }, false);
        Assert.Equal([BookingViolation.SelfBookingNotAllowed], Check(Laser(), jdoe, jdoe, "13:00", "14:00"));
        Assert.Empty(Check(Laser(), StaffUser(), jdoe, "13:00", "14:00"));
    }

    [Fact]
    public void Self_booking_requires_access()
    {
        var max = User("max", "staff");
        Assert.Equal([BookingViolation.NoAccess], Check(Laser(), max, max, "13:00", "14:00"));
    }

    [Fact]
    public void Booking_for_others_needs_the_permission()
    {
        var anna = User("anna", "laser");
        var carl = User("carl", "laser");
        Assert.Equal([BookingViolation.NotAllowedForOthers], Check(Laser(), carl, anna, "13:00", "14:00"));
        Assert.Empty(Check(Laser(), Admin, anna, "13:00", "14:00"));
    }

    [Fact]
    public void Booking_for_others_needs_access_of_the_target()
    {
        var ben = User("ben");
        Assert.Equal([BookingViolation.NoAccess], Check(Laser(), StaffUser(), ben, "13:00", "14:00"));
    }

    [Fact]
    public void Book_without_access_overrides_resource_and_value_access()
    {
        var max = User("max");
        Assert.Empty(Check(Printer(), StaffUser(withoutAccess: true), max, "13:00", "14:00", 12));
        Assert.Empty(Check(Printer(), Admin, max, "13:00", "14:00", 12));
    }

    [Fact]
    public void Book_without_access_needs_book_for_others()
    {
        var jdoe = new BookingParty("jdoe", new HashSet<string>(), false, MayBookSelf: true, MayBookWithoutAccess: true);
        var max = User("max");
        Assert.Equal([BookingViolation.NotAllowedForOthers, BookingViolation.NoAccess], Check(Laser(), jdoe, max, "13:00", "14:00"));
    }

    [Fact]
    public void Book_without_access_does_not_apply_to_oneself()
    {
        var staff = new BookingParty("staff", new HashSet<string>(), false, true, true, true);
        Assert.Equal([BookingViolation.NoAccess], Check(Laser(), staff, staff, "13:00", "14:00"));
    }

    [Fact]
    public void Slot_grid_and_minimum_duration()
    {
        var r = Laser();
        r.MinDurationMinutes = 60;
        var anna = User("anna", "laser");
        Assert.Equal([BookingViolation.NotOnSlotBoundary], Check(r, anna, anna, "13:15", "14:15"));
        Assert.Equal([BookingViolation.ShorterThanMinimum], Check(r, anna, anna, "13:00", "13:30"));
        Assert.Equal([BookingViolation.InvalidInterval], Check(r, anna, anna, "14:00", "13:00"));
    }

    [Fact]
    public void Role_schedule_extends_the_bookable_times()
    {
        var r = Laser();
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = "staff", ScheduleId = Staff.Id });
        var anna = User("anna", "laser");
        var sam = User("sam", "laser", "staff");
        Assert.Equal([BookingViolation.OutsideOpeningHours], Check(r, anna, anna, "09:00", "10:00"));
        Assert.Empty(Check(r, sam, sam, "09:00", "10:00"));
        Assert.Equal([1, 2], BookingRules.ApplicableScheduleIds(r, sam));
    }

    [Fact]
    public void Booking_must_fit_one_schedule_windows_are_not_combined()
    {
        var r = Laser();
        var morning = Schedule("Morning", 3).Open(DayOfWeek.Monday, "08:00", "12:00");
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = "early", ScheduleId = morning.Id });
        var schedules = new Dictionary<int, OpeningHoursSchedule>(Schedules) { [3] = morning };
        var eve = User("eve", "laser", "early");
        Assert.Equal([new BookingIssue(BookingViolation.OutsideOpeningHours)],
            BookingRules.Check(r, eve, eve, At("11:00"), At("13:00"), [], schedules));
    }

    [Fact]
    public void Booking_for_others_uses_schedules_of_the_target()
    {
        var r = Laser();
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = "staff", ScheduleId = Staff.Id });
        var staff = new BookingParty("staff-user", new HashSet<string> { "staff" }, false, MayBookForOthers: true);
        var anna = User("anna", "laser");
        Assert.Equal([BookingViolation.OutsideOpeningHours], Check(r, staff, anna, "09:00", "10:00"));
    }

    [Theory]
    [InlineData(EndRule.WithinOpeningHours, "17:00", "18:00", 0, true)]
    [InlineData(EndRule.WithinOpeningHours, "17:00", "19:00", 0, false)]
    [InlineData(EndRule.EndMayExceed, "17:00", "23:00", 0, true)]
    [InlineData(EndRule.EndMayExceed, "11:00", "13:00", 0, false)]
    [InlineData(EndRule.EndInLaterOpening, "17:00", "13:00", 1, true)]
    [InlineData(EndRule.EndInLaterOpening, "17:00", "19:00", 1, false)]
    [InlineData(EndRule.EndInLaterOpening, "17:00", "18:00", 0, true)]
    public void End_rules(EndRule rule, string start, string end, int endDays, bool fits) =>
        Assert.Equal(fits, BookingRules.FitsOpeningHours(rule, Lab, At(start), At(end, endDays)));

    [Fact]
    public void End_at_midnight_counts_as_end_of_previous_day()
    {
        var late = Schedule("Late", 4).Open(DayOfWeek.Monday, "20:00", "24:00");
        Assert.True(BookingRules.FitsOpeningHours(EndRule.EndInLaterOpening, late, At("22:00"), At("00:00", 1)));
    }

    [Fact]
    public void Required_option_missing_names_the_option()
    {
        var anna = User("anna", "laser");
        Assert.Equal([new BookingIssue(BookingViolation.OptionRequired, "Material")], Issues(Printer(), anna, anna, "13:00", "14:00"));
        Assert.Empty(Check(Printer(), anna, anna, "13:00", "14:00", 11));
        Assert.Empty(Check(Printer(), anna, anna, "13:00", "14:00", 11, 21));
    }

    [Fact]
    public void Two_values_of_one_option()
    {
        var anna = User("anna", "laser", "resin");
        Assert.Equal([new BookingIssue(BookingViolation.OptionValueTwice, "Material")], Issues(Printer(), anna, anna, "13:00", "14:00", 11, 12));
    }

    [Fact]
    public void Value_not_of_this_resource()
    {
        var anna = User("anna", "laser");
        Assert.Equal([BookingViolation.OptionUnknown], Check(Printer(), anna, anna, "13:00", "14:00", 11, 99));
    }

    [Fact]
    public void Restricted_value_needs_the_role()
    {
        var anna = User("anna", "laser");
        Assert.Equal([new BookingIssue(BookingViolation.OptionValueNoPermission, "Resin")], Issues(Printer(), anna, anna, "13:00", "14:00", 12));
        var rita = User("rita", "laser", "resin");
        Assert.Empty(Check(Printer(), rita, rita, "13:00", "14:00", 12));
        Assert.Empty(Check(Printer(), Admin, Admin, "13:00", "14:00", 12));
    }

    [Fact]
    public void Value_access_is_checked_for_the_target()
    {
        var anna = User("anna", "laser");
        Assert.Equal([BookingViolation.OptionValueNoPermission], Check(Printer(), StaffUser(), anna, "13:00", "14:00", 12));
    }

    [Fact]
    public void Reports_all_violations()
    {
        var ben = User("ben");
        var carl = User("carl");
        Assert.Equal(
            [BookingViolation.NotAllowedForOthers, BookingViolation.NoAccess, BookingViolation.NotOnSlotBoundary, BookingViolation.OutsideOpeningHours, BookingViolation.OptionRequired],
            Check(Printer(), carl, ben, "08:10", "09:10"));
    }

    /// <summary>
    /// "Sewing machine" (slot 60, end rule within opening hours) with "Booking type": "On site" without rules, "Lending" with slot length
    /// 1 day and end rule "end in a later opening window".
    /// </summary>
    private static Resource Sewing()
    {
        var r = Laser();
        r.BookableByAll = true;
        r.SlotMinutes = 60;
        var bookingType = new ResourceOption
        {
            Id = 30,
            Name = "Booking type",
            Values =
            [
                new ResourceOptionValue { Id = 31, OptionId = 30, Name = "On site" },
                new ResourceOptionValue { Id = 32, OptionId = 30, Name = "Lending", SlotMinutes = 1440, EndRule = EndRule.EndInLaterOpening },
            ],
        };
        r.Options.Add(new ResourceOptionAssignment { OptionId = 30, Option = bookingType, Required = true });
        return r;
    }

    private static List<BookingViolation> CheckSewing(DateTime start, DateTime end, int value)
    {
        var jdoe = User("jdoe");
        return BookingRules.Check(Sewing(), jdoe, jdoe, start, end, [value], Schedules).Select(i => i.Violation).ToList();
    }

    [Fact]
    public void Lending_for_two_days_uses_the_rules_of_the_value() =>
        Assert.Empty(CheckSewing(At("14:00"), At("14:00", 2), 32));

    [Fact]
    public void On_site_uses_the_rules_of_the_resource() =>
        Assert.Equal([BookingViolation.OutsideOpeningHours], CheckSewing(At("14:00"), At("14:00", 1), 31));

    [Fact]
    public void Lending_of_30_hours_is_not_a_multiple_of_the_slot_length()
    {
        var jdoe = User("jdoe");
        var issues = BookingRules.Check(Sewing(), jdoe, jdoe, At("14:00"), At("20:00", 1), [32], Schedules);
        Assert.Contains(new BookingIssue(BookingViolation.DurationNotMultipleOfStep, "Lending"), issues);
    }

    [Fact]
    public void Lending_starts_and_ends_on_the_grid_of_the_resource() =>
        Assert.Contains(BookingViolation.NotOnSlotBoundary, CheckSewing(At("14:30"), At("14:30", 1), 32));

    [Fact]
    public void Lending_shorter_than_one_day_is_below_the_minimum() =>
        Assert.Contains(BookingViolation.ShorterThanMinimum, CheckSewing(At("14:00"), At("16:00"), 32));

    [Fact]
    public void Effective_rules_take_empty_settings_from_the_resource()
    {
        var resource = Sewing();
        resource.MinDurationMinutes = 120;
        var endOnly = new ResourceOptionValue { Name = "Late", EndRule = EndRule.EndMayExceed };
        var minOnly = new ResourceOptionValue { Name = "Long", MinDurationMinutes = 240 };

        Assert.Equal(new BookingRuleSet(60, 60, 120, EndRule.WithinOpeningHours, null), BookingRules.Effective(resource, []));
        Assert.Equal(new BookingRuleSet(60, 60, 120, EndRule.EndMayExceed, endOnly), BookingRules.Effective(resource, [endOnly]));
        Assert.Equal(new BookingRuleSet(60, 60, 240, EndRule.WithinOpeningHours, minOnly), BookingRules.Effective(resource, [minOnly]));
        var lending = resource.Options[0].Option!.Values[1];
        Assert.Equal(new BookingRuleSet(60, 1440, 1440, EndRule.EndInLaterOpening, lending), BookingRules.Effective(resource, [lending]));
    }
}
