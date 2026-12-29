using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Payments;
using Slotter.Wallets;

namespace Slotter.Tests.Bookings;

/// <summary>
/// Loans through <see cref="BookingService"/> (spec lending). "Camera" is lendable, 10.00 per day, slot 1 hour, end in a later opening;
/// "desk" holds "Complete bookings" and "Book for others". The clock starts Monday 09:00.
/// </summary>
public sealed class LoanServiceTests : BookingTestBase
{
    private ApplicationUser _desk = null!;
    private int _camera;

    private async Task InitLoansAsync(Action<Resource>? configure = null)
    {
        await InitAsync();
        _desk = await F.CreateUserAsync("desk", email: "desk@example.org");
        var role = (await F.Roles(Scope).SaveAsync(Admin, null, "Desk",
            [Permissions.CompleteBookings, Permissions.BookForOthers, Permissions.BookResources])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, _desk.Id)).Succeeded);
        _camera = await CreateResourceAsync("Camera", r =>
        {
            r.Price = 10m;
            r.PriceUnit = PriceUnit.Day;
            r.SlotMinutes = 60;
            r.EndRule = EndRule.EndInLaterOpening;
            r.Lendable = true;
            configure?.Invoke(r);
        });
    }

    private IDbContextFactory<ApplicationDbContext> Db => Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();

    /// <summary>A loan of "Camera" for jdoe Monday 13:00 to Wednesday 13:00.</summary>
    private Task<int> LoanAsync(IReadOnlyList<string>? devices = null) =>
        BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday.AddDays(2), "13:00"), _camera) with { Devices = devices });

    private async Task<int> LentLoanAsync()
    {
        var id = await LoanAsync();
        F.Time.SetLocal(At(Monday, "12:00"));
        Assert.True((await Bookings.HandOverAsync(P(_desk), id, null)).Succeeded);
        return id;
    }

    private async Task CreditAsync(ApplicationUser user, decimal amount)
    {
        var result = await Scope.ServiceProvider.GetRequiredService<WalletService>().CreditAsync(Admin, user.Id, amount, "Top-up");
        Assert.True(result.Succeeded, result.Problem?.ToString());
    }

    [Fact]
    public async Task Booking_of_a_lendable_resource_is_a_reserved_loan_with_devices()
    {
        await InitLoansAsync();
        var id = await LoanAsync(["Tripod", " ", "SD card 64 GB"]);

        var details = (await Bookings.GetAsync(P(Jdoe), id))!;
        Assert.True(details.Booking.IsLoan);
        Assert.Equal(["Tripod", "SD card 64 GB"], details.Booking.Devices);
        Assert.Equal(LoanState.Reserved, details.Loan!.State);
        Assert.Equal(LoanState.Reserved, Assert.Single(await Bookings.GetMineAsync(P(Jdoe), false)).Loan);
    }

    [Fact]
    public async Task Too_many_devices_are_rejected()
    {
        await InitLoansAsync();
        var result = await Bookings.CreateAsync(P(Jdoe), Request(Jdoe, At(Monday, "13:00"), At(Monday, "15:00"), _camera)
            with { Devices = Enumerable.Range(1, 21).Select(i => $"Device {i}").ToList() });

        Assert.Equal(BookingFields.Devices, Assert.Single(result.Problems).Field);
    }

    [Fact]
    public async Task Hand_over_stores_answers_and_records_history_and_event()
    {
        await InitLoansAsync(r => r.FieldAssignments =
        [
            BookingFieldAssignment.New(new BookingField
            {
                Name = "complete", Label = "Device complete and working", Type = BookingAttributeType.Checkbox, Phase = BookingFieldPhase.HandOver,
                Required = true,
            }),
        ]);
        var id = await LoanAsync();
        var field = (await Resources.GetAsync(_camera))!.FieldAssignments.Single().FieldId;
        F.Time.SetLocal(At(Monday, "12:30"));

        Assert.Equal(BookingProblemCode.NotAllowed, Assert.Single((await Bookings.HandOverAsync(P(Jdoe), id, null)).Problems).Code);
        var missing = await Bookings.HandOverAsync(P(_desk), id, null);
        Assert.Contains(missing.Problems, p => p.Field == BookingFields.Attribute("field:" + field));
        Assert.True((await Bookings.HandOverAsync(P(_desk), id, new Dictionary<string, string?> { ["field:" + field] = "true" }, ["Tripod"])).Succeeded);

        var details = (await Bookings.GetAsync(P(_desk), id))!;
        Assert.Equal(LoanState.Lent, details.Loan!.State);
        Assert.Equal("desk", details.Loan.HandedOverBy!.UserName);
        Assert.Null(details.SelfCancelUntil);
        Assert.Equal(["Tripod"], details.Booking.Devices);
        var entry = details.History[0];
        Assert.Equal(BookingChangeKind.HandedOver, entry.Kind);
        Assert.Contains(entry.Fields, f => f.Field == BookingFields.HandOver && f.After.Single().StartsWith("Device complete and working"));
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.LoanHandedOver);
        Assert.Equal(BookingProblemCode.AlreadyHandedOver, Assert.Single((await Bookings.HandOverAsync(P(_desk), id, null)).Problems).Code);
    }

    [Fact]
    public async Task Hand_over_before_the_start_day_and_after_the_end_is_rejected()
    {
        await InitLoansAsync();
        var id = await BookAsync(Jdoe, Request(Jdoe, At(Monday.AddDays(1), "13:00"), At(Monday.AddDays(2), "13:00"), _camera));

        Assert.Equal(BookingProblemCode.LoanStartsLater, Assert.Single((await Bookings.HandOverAsync(P(_desk), id, null)).Problems).Code);

        F.Time.SetLocal(At(Monday.AddDays(3), "09:00"));
        Assert.Equal(LoanState.NotPickedUp, (await Bookings.GetAsync(P(_desk), id))!.Loan!.State);
        Assert.False((await Bookings.GetAsync(P(_desk), id))!.Loan!.CanHandOver);
    }

    [Fact]
    public async Task Lent_loan_cannot_be_cancelled_and_reserved_loan_cannot_be_returned()
    {
        await InitLoansAsync();
        var reserved = await LoanAsync();
        F.Time.SetLocal(At(Monday, "12:00"));
        Assert.Equal(BookingProblemCode.NotHandedOver, Assert.Single((await Bookings.CompleteAsync(P(_desk), reserved, null)).Problems).Code);

        Assert.True((await Bookings.HandOverAsync(P(_desk), reserved, null)).Succeeded);
        Assert.Equal(BookingProblemCode.LoanHandedOver, Assert.Single((await Bookings.CancelAsync(P(_desk), reserved)).Problems).Code);
    }

    [Fact]
    public async Task Early_return_frees_the_resource_and_keeps_the_price()
    {
        await InitLoansAsync();
        var id = await LentLoanAsync();
        F.Time.SetLocal(At(Monday.AddDays(1), "13:00"));

        Assert.True((await Bookings.CompleteAsync(P(_desk), id, null)).Succeeded);

        var details = (await Bookings.GetAsync(P(_desk), id))!;
        Assert.Equal(LoanState.Returned, details.Loan!.State);
        Assert.Equal(20m, details.Booking.Total);
        Assert.Equal(At(Monday.AddDays(1), "13:00"), details.Booking.ReturnedAt);
        await BookAsync(Anna, At(Monday.AddDays(1), "14:00"), At(Monday.AddDays(1), "16:00"), _camera);
    }

    [Fact]
    public async Task Extension_is_checked_and_paid_from_the_wallet()
    {
        await InitLoansAsync();
        var id = await LentLoanAsync();
        await BookAsync(Anna, At(Monday.AddDays(2), "15:00"), At(Monday.AddDays(2), "16:00"), _camera);
        F.Time.SetLocal(At(Monday.AddDays(1), "12:00"));
        var thursday = At(Monday.AddDays(3), "13:00");
        var wallet = new ExtensionPayment(ExtensionPaymentKind.Wallet);

        var conflict = await Bookings.ExtendAsync(P(Jdoe), id, thursday, wallet);
        Assert.Equal(BookingProblemCode.Conflict, Assert.Single(conflict.Problems).Code);

        Assert.Equal(BookingProblemCode.EndNotLater,
            Assert.Single((await Bookings.ExtendAsync(P(Jdoe), id, At(Monday.AddDays(2), "13:00"), wallet)).Problems).Code);
        Assert.Equal(0.42m, await Bookings.GetExtensionAmountAsync(id, At(Monday.AddDays(2), "14:00")));
        await CreditAsync(Jdoe, 0.2m);
        Assert.Equal(BookingProblemCode.WalletBalanceTooLow,
            Assert.Single((await Bookings.ExtendAsync(P(Jdoe), id, At(Monday.AddDays(2), "15:00"), wallet)).Problems).Code);
        Assert.Equal(At(Monday.AddDays(2), "13:00"), (await LoadAsync(id))!.End);

        await CreditAsync(Jdoe, 50m);
        Assert.True((await Bookings.ExtendAsync(P(Jdoe), id, At(Monday.AddDays(2), "15:00"), wallet)).Succeeded);

        var details = (await Bookings.GetAsync(P(Jdoe), id))!;
        Assert.Equal(At(Monday.AddDays(2), "15:00"), details.Booking.End);
        Assert.Equal(BookingChangeKind.Extended, details.History[0].Kind);
        Assert.Contains(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.LoanExtended);
        Assert.Equal(decimal.Round(20m + 20m / 24, 2), decimal.Round(details.Booking.Total, 2));
    }

    [Fact]
    public async Task Extension_to_a_later_day_costs_the_added_days_and_staff_record_a_manual_payment()
    {
        await InitLoansAsync();
        var id = await LentLoanAsync();
        Assert.True((await Bookings.SetPaidAsync(P(_desk), id, true)).Succeeded);
        F.Time.SetLocal(At(Monday.AddDays(1), "12:00"));
        var thursday = At(Monday.AddDays(3), "13:00");

        Assert.Equal(10m, await Bookings.GetExtensionAmountAsync(id, thursday));
        Assert.Equal(BookingProblemCode.ExtensionNotPaid,
            Assert.Single((await Bookings.ExtendAsync(P(Jdoe), id, thursday, new ExtensionPayment(ExtensionPaymentKind.Manual))).Problems).Code);
        Assert.True((await Bookings.ExtendAsync(P(_desk), id, thursday, new ExtensionPayment(ExtensionPaymentKind.Manual, "Receipt 1043"))).Succeeded);

        var details = (await Bookings.GetAsync(P(_desk), id))!;
        Assert.Equal(30m, details.Booking.Total);
        Assert.Equal(PaymentStatus.Paid, details.Payment!.Status);
        Assert.Equal("Receipt 1043", details.Payment.Details);
    }

    [Fact]
    public async Task Extension_after_the_end_is_rejected()
    {
        await InitLoansAsync();
        var id = await LentLoanAsync();
        F.Time.SetLocal(At(Monday.AddDays(2), "14:00"));

        var result = await Bookings.ExtendAsync(P(Jdoe), id, At(Monday.AddDays(3), "13:00"), new ExtensionPayment(ExtensionPaymentKind.Wallet));

        Assert.Equal(BookingProblemCode.LoanEnded, Assert.Single(result.Problems).Code);
        Assert.Equal(LoanState.Overdue, (await Bookings.GetAsync(P(_desk), id))!.Loan!.State);
        Assert.Contains(await Bookings.GetMineAsync(P(Jdoe), false), b => b.Id == id && b.Loan == LoanState.Overdue);
    }

    [Theory]
    [InlineData(LateFeeKind.Amount, false, 10.00)]
    [InlineData(LateFeeKind.Amount, true, 0.00)]
    [InlineData(LateFeeKind.Factor, false, 1.88)]
    public async Task Late_fee_on_return(LateFeeKind kind, bool waive, double expectedFee)
    {
        var expected = decimal.Round((decimal)expectedFee, 2);
        await InitLoansAsync(r =>
        {
            r.LateFeeKind = kind;
            r.LateFee = kind == LateFeeKind.Amount ? 5m : 1.5m;
            r.LateFeeUnit = PriceUnit.Day;
        });
        var id = await LentLoanAsync();
        // Amount: Wednesday 13:00 to Friday 12:00 starts 2 days; factor: Wednesday 13:00 to 15:30 is 3 slots of 1 hour, 1.5 × 1.25.
        F.Time.SetLocal(kind == LateFeeKind.Factor ? At(Monday.AddDays(2), "15:30") : At(Monday.AddDays(4), "12:00"));
        Assert.Equal(waive ? 10m : expected, (await Bookings.GetAsync(P(_desk), id))!.Loan!.LateFee);
        Assert.True((await Bookings.CompleteAsync(P(_desk), id, null, waiveLateFee: waive)).Succeeded);

        var booking = (await LoadAsync(id))!;
        Assert.Equal(expected, booking.LateFee);
        Assert.Equal(booking.Total - expected, BookingPrice.For(booking.Rates, booking.Start, booking.End));
    }

    [Fact]
    public async Task Returned_in_time_has_no_late_fee()
    {
        await InitLoansAsync(r => (r.LateFeeKind, r.LateFee) = (LateFeeKind.Amount, 5m));
        var id = await LentLoanAsync();
        F.Time.SetLocal(At(Monday.AddDays(2), "12:00"));

        Assert.True((await Bookings.CompleteAsync(P(_desk), id, null)).Succeeded);
        Assert.Equal(0m, (await LoadAsync(id))!.LateFee);
    }

    [Fact]
    public async Task Loan_without_a_resource()
    {
        await InitLoansAsync();
        var request = new LoanRequest(Jdoe.Id, At(Monday, "10:00"), At(Monday.AddDays(4), "10:00"), ["Soldering iron"], 5m);

        Assert.Equal(BookingProblemCode.NotAllowed, Assert.Single((await Bookings.CreateLoanAsync(P(Jdoe), request)).Problems).Code);
        Assert.Equal(BookingFields.Devices,
            Assert.Single((await Bookings.CreateLoanAsync(P(_desk), request with { Devices = [] })).Problems).Field);
        Assert.Equal(BookingFields.Price,
            Assert.Single((await Bookings.CreateLoanAsync(P(_desk), request with { Price = -1m })).Problems).Field);
        var result = await Bookings.CreateLoanAsync(P(_desk), request);
        Assert.True(result.Succeeded);
        var free = await Bookings.CreateLoanAsync(P(_desk), request with { Devices = ["Multimeter"], Price = null });

        var details = (await Bookings.GetAsync(P(Jdoe), result.Id!.Value))!;
        Assert.Null(details.Booking.ResourceId);
        Assert.Equal(["Soldering iron"], details.Booking.Devices);
        Assert.Equal("Soldering iron", details.Booking.ResourceName);
        Assert.Equal(5m, details.Booking.Total);
        Assert.Equal(LoanState.Reserved, details.Loan!.State);
        Assert.False(details.CanChange);
        Assert.False(details.Loan.CanExtend);
        var freeDetails = (await Bookings.GetAsync(P(Jdoe), free.Id!.Value))!;
        Assert.Equal(0m, freeDetails.Booking.Total);
        Assert.Null(freeDetails.Payment);
    }

    [Fact]
    public async Task Loan_without_a_resource_is_extended_by_staff_with_an_added_amount()
    {
        await InitLoansAsync();
        var id = (await Bookings.CreateLoanAsync(P(_desk), new LoanRequest(Jdoe.Id, At(Monday, "10:00"), At(Monday.AddDays(4), "10:00"),
            ["Soldering iron"], 5m))).Id!.Value;
        Assert.True((await Bookings.HandOverAsync(P(_desk), id, null)).Succeeded);
        var monday = At(Monday.AddDays(7), "10:00");

        Assert.Equal(BookingProblemCode.NotAllowed,
            Assert.Single((await Bookings.ExtendAsync(P(Jdoe), id, monday, new ExtensionPayment(ExtensionPaymentKind.Wallet), 2m)).Problems).Code);
        Assert.True((await Bookings.ExtendAsync(P(_desk), id, monday, new ExtensionPayment(ExtensionPaymentKind.Manual), 2m)).Succeeded);

        var booking = (await LoadAsync(id))!;
        Assert.Equal(monday, booking.End);
        Assert.Equal(7m, booking.Total);
        Assert.True((await Bookings.SetDevicesAsync(P(_desk), id, ["Soldering iron", "Stand"])).Succeeded);
        Assert.Equal("Soldering iron, Stand", (await LoadAsync(id))!.ResourceName);
    }

    [Fact]
    public async Task Loans_page_lists_overdue_first_and_requires_complete_bookings()
    {
        await InitLoansAsync();
        var drill = await CreateResourceAsync("Drill", r => (r.Lendable, r.EndRule, r.SlotMinutes) = (true, EndRule.EndInLaterOpening, 60));
        var overdue = await BookAsync(Anna, Request(Anna, At(Monday, "13:00"), At(Monday, "15:00"), drill));
        F.Time.SetLocal(At(Monday, "13:30"));
        Assert.True((await Bookings.HandOverAsync(P(_desk), overdue, null)).Succeeded);
        var reserved = await BookAsync(Jdoe, Request(Jdoe, At(Monday, "16:00"), At(Monday.AddDays(1), "13:00"), _camera));
        F.Time.SetLocal(At(Monday, "15:30"));

        Assert.Null(await Bookings.GetLoansAsync(P(Jdoe)));
        var loans = (await Bookings.GetLoansAsync(P(_desk)))!;
        Assert.Equal([(overdue, LoanState.Overdue), (reserved, LoanState.Reserved)], loans.Select(l => (l.Id, l.State)));
    }

    [Fact]
    public async Task Overdue_email_is_sent_once()
    {
        await InitLoansAsync(r => (r.LateFeeKind, r.LateFee) = (LateFeeKind.Amount, 5m));
        var id = await LentLoanAsync();
        var reminders = ActivatorUtilities.CreateInstance<BookingReminderService>(F.Services);
        F.Time.SetLocal(At(Monday.AddDays(2), "12:00"));
        await reminders.SendDueAsync();
        Assert.DoesNotContain(F.Emails.Sent, m => m.Type == EmailTypes.LoanOverdue);

        F.Time.SetLocal(At(Monday.AddDays(2), "13:05"));
        await reminders.SendDueAsync();
        await reminders.SendDueAsync();

        var mail = Assert.Single(F.Emails.Sent, m => m.Type == EmailTypes.LoanOverdue);
        Assert.Equal("jdoe@example.org", mail.To.Address);
        Assert.Contains("Camera", mail.TextBody);
        Assert.NotNull((await LoadAsync(id))!.OverdueNoticeSentAt);
    }
}
