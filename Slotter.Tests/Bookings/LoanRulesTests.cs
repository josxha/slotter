using Slotter.Bookables;
using Slotter.Bookings;

namespace Slotter.Tests.Bookings;

public sealed class LoanRulesTests
{
    private static readonly DateTime Monday = new(2027, 1, 4);
    private static readonly PriceRates PerDay = new(0m, 10m);

    [Fact]
    public void Devices_are_trimmed_and_checked()
    {
        Assert.Equal(["Tripod", "Lens"], LoanRules.CleanDevices([" Tripod ", "", null, "Lens"]));
        Assert.Equal(BookingProblemCode.DevicesRequired, Assert.Single(LoanRules.CheckDevices([], required: true)).Code);
        Assert.Empty(LoanRules.CheckDevices([], required: false));
        Assert.Equal(BookingProblemCode.DevicesTooMany,
            Assert.Single(LoanRules.CheckDevices(Enumerable.Repeat("x", Booking.MaxDevices + 1).ToList(), false)).Code);
        Assert.Equal(BookingProblemCode.DeviceTooLong, Assert.Single(LoanRules.CheckDevices([new string('x', Booking.DeviceMaxLength + 1)], false)).Code);
    }

    [Fact]
    public void Name_of_a_loan_without_resource_is_cut()
    {
        Assert.Equal("Soldering iron, Stand", LoanRules.NameOf(["Soldering iron", "Stand"]));
        Assert.Equal(Resource.NameMaxLength, LoanRules.NameOf([new string('x', 500)]).Length);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(0.0, true)]
    [InlineData(2.5, true)]
    [InlineData(-1.0, false)]
    [InlineData(1.234, false)]
    public void Amounts(double? amount, bool valid) => Assert.Equal(valid, LoanRules.IsValidAmount((decimal?)amount));

    [Theory]
    [InlineData(LateFeeKind.None, 5, PriceUnit.Day, "2027-01-05T12:00", 0)]
    [InlineData(LateFeeKind.Amount, 5, PriceUnit.Day, "2027-01-04T09:00", 0)]
    [InlineData(LateFeeKind.Amount, 5, PriceUnit.Day, "2027-01-05T12:00", 10)]
    [InlineData(LateFeeKind.Amount, 2, PriceUnit.Hour, "2027-01-04T11:30", 4)]
    [InlineData(LateFeeKind.Amount, 20, PriceUnit.Week, "2027-01-12T10:00", 40)]
    [InlineData(LateFeeKind.Factor, 1.5, PriceUnit.Day, "2027-01-04T15:00", 15)]
    public void Late_fee(LateFeeKind kind, double fee, PriceUnit unit, string returned, double expected)
    {
        var end = Monday.AddHours(kind == LateFeeKind.Factor ? 0 : 10);
        var slot = kind == LateFeeKind.Factor ? 24 * 60 : 60;
        Assert.Equal((decimal)expected, LoanRules.LateFee(kind, (decimal)fee, unit, PerDay, slot, end, DateTime.Parse(returned)));
    }

    [Fact]
    public void Loan_states()
    {
        var loan = new Booking { IsLoan = true, Start = Monday.AddHours(10), End = Monday.AddHours(12) };
        Assert.Null(new Booking().LoanStateAt(Monday));
        Assert.Equal(LoanState.Reserved, loan.LoanStateAt(Monday));
        Assert.Equal(LoanState.NotPickedUp, loan.LoanStateAt(Monday.AddHours(13)));
        loan.HandedOverAt = Monday.AddHours(10);
        Assert.Equal(LoanState.Lent, loan.LoanStateAt(Monday.AddHours(11)));
        Assert.Equal(LoanState.Overdue, loan.LoanStateAt(Monday.AddHours(13)));
        loan.CompletedAt = Monday.AddHours(13);
        Assert.Equal(LoanState.Returned, loan.LoanStateAt(Monday.AddHours(14)));
        Assert.Equal(LoanState.Cancelled, new Booking { IsLoan = true, CancelledAt = Monday }.LoanStateAt(Monday));
    }

    [Fact]
    public void Hand_over_and_extension_problems()
    {
        var loan = new Booking { IsLoan = true, Start = Monday.AddDays(1).AddHours(10), End = Monday.AddDays(2) };
        Assert.Equal(BookingProblemCode.NotALoan, LoanRules.HandOverProblem(new Booking(), Monday)!.Code);
        Assert.Equal(BookingProblemCode.LoanStartsLater, LoanRules.HandOverProblem(loan, Monday)!.Code);
        Assert.Null(LoanRules.HandOverProblem(loan, Monday.AddDays(1)));
        Assert.Equal(BookingProblemCode.EndNotLater, LoanRules.ExtendProblem(loan, loan.End, Monday)!.Code);
        Assert.Equal(BookingProblemCode.LoanEnded, LoanRules.ExtendProblem(loan, loan.End.AddDays(1), loan.End)!.Code);
        Assert.Null(LoanRules.ExtendProblem(loan, loan.End.AddDays(1), Monday));
    }

    [Fact]
    public void Hand_over_needs_an_open_loan_before_its_end()
    {
        var loan = new Booking { IsLoan = true, Start = Monday.AddHours(13), End = Monday.AddDays(2).AddHours(13) };

        Assert.Equal(BookingProblemCode.NotALoan, LoanRules.HandOverProblem(new Booking { Start = loan.Start, End = loan.End }, Monday)!.Code);
        Assert.Equal(BookingProblemCode.Cancelled,
            LoanRules.HandOverProblem(new Booking { IsLoan = true, Start = loan.Start, End = loan.End, CancelledAt = DateTime.UtcNow }, Monday)!.Code);
        Assert.Equal(BookingProblemCode.Ended, LoanRules.HandOverProblem(loan, loan.End)!.Code);
        Assert.Null(LoanRules.HandOverProblem(loan, Monday.AddHours(9)));
    }
}
