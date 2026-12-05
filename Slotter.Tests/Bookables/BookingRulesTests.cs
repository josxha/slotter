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
        r.SelfBookingEveryone = false;
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.Access });
        r.Roles.Add(new ResourceRole { RoleId = "laser", Kind = ResourceRoleKind.SelfBooking });
        return r;
    }

    private static BookingParty User(string id, params string[] roles) => new(id, roles.ToHashSet(), false, false);

    private static readonly BookingParty Admin = new("admin", new HashSet<string>(), true, true);

    private static DateTime At(string hhmm, int days = 0) => Monday.AddDays(days).AddMinutes(M(hhmm));

    private static List<BookingViolation> Check(Resource r, BookingParty booker, BookingParty target, string start, string end, int? material = null) =>
        BookingRules.Check(r, booker, target, At(start), At(end), material, Schedules);

    [Fact]
    public void Role_holder_may_book()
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
        r.SelfBookingEveryone = true;
        var ben = User("ben");
        Assert.Empty(Check(r, ben, ben, "13:00", "14:00"));
    }

    [Fact]
    public void Administrator_always_has_access_and_may_book_self()
    {
        Assert.Empty(Check(Laser(), Admin, Admin, "13:00", "14:00"));
    }

    [Fact]
    public void Access_without_self_booking_needs_someone_else_to_book()
    {
        var r = Laser();
        r.Roles.RemoveAll(x => x.Kind == ResourceRoleKind.SelfBooking);
        var anna = User("anna", "laser");
        Assert.Equal([BookingViolation.SelfBookingNotAllowed], Check(r, anna, anna, "13:00", "14:00"));

        var staff = new BookingParty("staff", new HashSet<string>(), false, true);
        Assert.Empty(Check(r, staff, anna, "13:00", "14:00"));
    }

    [Fact]
    public void Self_booking_everyone_applies_to_all_with_access()
    {
        var r = Laser();
        r.Roles.RemoveAll(x => x.Kind == ResourceRoleKind.SelfBooking);
        r.SelfBookingEveryone = true;
        var anna = User("anna", "laser");
        Assert.Empty(Check(r, anna, anna, "13:00", "14:00"));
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
        var staff = new BookingParty("staff", new HashSet<string>(), false, true);
        var ben = User("ben");
        Assert.Equal([BookingViolation.NoAccess], Check(Laser(), staff, ben, "13:00", "14:00"));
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
        Assert.Equal([BookingViolation.OutsideOpeningHours],
            BookingRules.Check(r, eve, eve, At("11:00"), At("13:00"), null, schedules));
    }

    [Fact]
    public void Booking_for_others_uses_schedules_of_the_target()
    {
        var r = Laser();
        r.RoleSchedules.Add(new ResourceRoleSchedule { RoleId = "staff", ScheduleId = Staff.Id });
        var staff = new BookingParty("staff-user", new HashSet<string> { "staff" }, false, true);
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
    public void Material_rules()
    {
        var r = Laser();
        r.Materials.Add(new ResourceMaterial { Id = 7, Name = "Acrylic" });
        r.MaterialRequired = true;
        var anna = User("anna", "laser");
        Assert.Equal([BookingViolation.MaterialRequired], Check(r, anna, anna, "13:00", "14:00"));
        Assert.Equal([BookingViolation.MaterialUnknown], Check(r, anna, anna, "13:00", "14:00", 8));
        Assert.Empty(Check(r, anna, anna, "13:00", "14:00", 7));
    }

    [Fact]
    public void Reports_all_violations()
    {
        var r = Laser();
        r.MaterialRequired = true;
        var ben = User("ben");
        var carl = User("carl");
        Assert.Equal(
            [BookingViolation.NotAllowedForOthers, BookingViolation.NoAccess, BookingViolation.NotOnSlotBoundary, BookingViolation.OutsideOpeningHours, BookingViolation.MaterialRequired],
            Check(r, carl, ben, "08:10", "09:10"));
    }
}
