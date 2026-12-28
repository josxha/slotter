using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Payments;

namespace Slotter.Tests.Bookings;

public sealed class BookingPaymentTests : BookingTestBase
{
    private async Task<(int Paid, int Free)> BookPaidAndFreeAsync()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Price = 12m);
        var printer = await CreateResourceAsync("Prusa MK4", r => r.Price = 0m);
        return (await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser),
            await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer));
    }

    [Fact]
    public async Task New_booking_with_a_total_is_not_paid_free_booking_has_no_status()
    {
        var (paid, free) = await BookPaidAndFreeAsync();

        var details = (await Bookings.GetAsync(P(Assistant), paid))!;
        Assert.Equal(new BookingPayment(PaymentStatus.NotPaid, null, null, Open: 12m), details.Payment);
        Assert.True(details.CanSetPayment);
        var freeDetails = (await Bookings.GetAsync(P(Assistant), free))!;
        Assert.Null(freeDetails.Payment);
        Assert.False(freeDetails.CanSetPayment);
    }

    [Fact]
    public async Task Staff_marks_paid_and_back_with_time_user_history_and_event_log()
    {
        var (paid, _) = await BookPaidAndFreeAsync();
        F.Time.SetLocal(At(Monday, "10:15"));

        Assert.True((await Bookings.SetPaidAsync(P(Assistant), paid, true)).Succeeded);

        var details = (await Bookings.GetAsync(P(Jdoe), paid))!;
        Assert.Equal(PaymentStatus.Paid, details.Payment!.Status);
        Assert.Equal("assistant", details.Payment.By!.UserName);
        Assert.Equal(At(Monday, "09:15"), details.Payment.At); // UTC
        Assert.False(details.CanSetPayment);
        var change = Assert.Single(details.History[0].Fields, f => f.Field == BookingFields.Payment);
        Assert.Contains(details.History[0].Fields, f => f.Field == BookingFields.PaymentManual && f.After.SequenceEqual(["12.00"]));
        Assert.Equal(["NotPaid"], change.Before);
        Assert.Equal(["Paid"], change.After);
        var entry = (await F.EventsAsync()).Single(e => e.Type == EventTypes.Bookings.PaymentChanged);
        Assert.Equal(("assistant", "Paid"), (entry.ActorName, entry.Details[EventDetailKeys.Payment]));

        Assert.True((await Bookings.SetPaidAsync(P(Assistant), paid, false)).Succeeded);
        Assert.Equal(PaymentStatus.NotPaid, (await Bookings.GetAsync(P(Assistant), paid))!.Payment!.Status);
        Assert.Equal(2, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Bookings.PaymentChanged));
        // Both changes are kept in order, as set by hand (no provider).
        await using var db = await Db.CreateDbContextAsync();
        var entries = await db.Payments.Where(p => p.BookingId == paid).OrderBy(p => p.Id).ToListAsync();
        Assert.Equal([PaymentStatus.Paid, PaymentStatus.NotPaid], entries.Select(p => p.Status));
        Assert.True(entries[0].Id < entries[1].Id);
        Assert.All(entries, p => Assert.Null(p.Provider));
    }

    [Fact]
    public async Task Setting_the_current_status_again_changes_nothing()
    {
        var (paid, _) = await BookPaidAndFreeAsync();

        Assert.True((await Bookings.SetPaidAsync(P(Assistant), paid, false)).Succeeded);

        Assert.Single((await Bookings.GetAsync(P(Assistant), paid))!.History);
        Assert.DoesNotContain(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.PaymentChanged);
    }

    [Fact]
    public async Task Owner_without_permission_free_booking_and_unknown_booking_are_rejected()
    {
        var (paid, free) = await BookPaidAndFreeAsync();

        Assert.Equal([BookingProblemCode.NotAllowed], (await Bookings.SetPaidAsync(P(Jdoe), paid, true)).Problems.Select(p => p.Code));
        Assert.Equal([BookingProblemCode.BookingNotFound], (await Bookings.SetPaidAsync(P(Anna), paid, true)).Problems.Select(p => p.Code));
        Assert.Equal([BookingProblemCode.NoPayment], (await Bookings.SetPaidAsync(P(Assistant), free, true)).Problems.Select(p => p.Code));
        Assert.Equal(PaymentStatus.NotPaid, (await Bookings.GetAsync(P(Jdoe), paid))!.Payment!.Status);
    }

    [Fact]
    public async Task Lists_show_the_status_and_all_bookings_filter_by_it()
    {
        var (paid, free) = await BookPaidAndFreeAsync();
        var unpaid = await BookAsync(Anna, At(Monday, "15:00"), At(Monday, "16:00"), (await LoadAsync(paid))!.ResourceId!.Value);
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), paid, true)).Succeeded);

        var mine = await Bookings.GetMineAsync(P(Jdoe), false);
        Assert.Equal(PaymentStatus.Paid, mine.Single(b => b.Id == paid).Payment);
        Assert.Null(mine.Single(b => b.Id == free).Payment);

        async Task<List<int>> FilterAsync(PaymentStatus? status) =>
            (await Bookings.GetAllAsync(P(Assistant), new BookingFilter(Payment: status), 0, 25))!.Items.Select(b => b.Id).Order().ToList();
        Assert.Equal([paid], await FilterAsync(PaymentStatus.Paid));
        Assert.Equal([unpaid], await FilterAsync(PaymentStatus.NotPaid));
        Assert.Equal(new[] { paid, free, unpaid }.Order().ToList(), await FilterAsync(null));
    }

    [Fact]
    public async Task Booking_whose_total_rounds_to_zero_is_in_no_payment_filter()
    {
        await InitAsync();
        var cheap = await CreateResourceAsync("Cheap", r => (r.Price, r.SlotMinutes) = (0.01m, 15));
        var cent = await CreateResourceAsync("Cent", r => (r.Price, r.SlotMinutes) = (0.02m, 15));
        var zero = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "13:15"), cheap);
        var rounded = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "13:15"), cent);
        Assert.Equal((0m, 0.01m), ((await LoadAsync(zero))!.Total, (await LoadAsync(rounded))!.Total));

        var notPaid = (await Bookings.GetAllAsync(P(Assistant), new BookingFilter(Payment: PaymentStatus.NotPaid), 0, 25))!.Items;

        Assert.Equal([rounded], notPaid.Select(b => b.Id));
    }

    [Fact]
    public async Task Short_booking_at_a_day_price_is_in_the_payment_filter_only_if_its_total_is_above_zero()
    {
        await InitAsync();
        var below = await CreateResourceAsync("Below", r => (r.Price, r.PriceUnit, r.SlotMinutes) = (0.47m, PriceUnit.Day, 15));
        var cent = await CreateResourceAsync("Cent", r => (r.Price, r.PriceUnit, r.SlotMinutes) = (0.48m, PriceUnit.Day, 15));
        var zero = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "13:15"), below);
        var rounded = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "13:15"), cent);
        Assert.Equal((0m, 0.01m), ((await LoadAsync(zero))!.Total, (await LoadAsync(rounded))!.Total));

        var notPaid = (await Bookings.GetAllAsync(P(Assistant), new BookingFilter(Payment: PaymentStatus.NotPaid), 0, 25))!.Items;

        Assert.Equal([rounded], notPaid.Select(b => b.Id));
    }

    private IDbContextFactory<ApplicationDbContext> Db => Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>();

    [Fact]
    public async Task Anonymizing_a_booking_removes_the_payment_actor_and_keeps_the_status()
    {
        var (paid, _) = await BookPaidAndFreeAsync();
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), paid, true)).Succeeded);

        await using (var db = await Db.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            Assert.Equal(2, await BookingAnonymizer.AnonymizeAsync(db, db.Bookings, CancellationToken.None));
            await tx.CommitAsync();
        }

        await using var check = await Db.CreateDbContextAsync();
        var payment = await check.Payments.SingleAsync(p => p.BookingId == paid);
        Assert.Equal((PaymentStatus.Paid, (string?)null), (payment.Status, payment.ById));
        Assert.Equal(0, await BookingAnonymizer.WithPersonalData(check, check.Bookings).CountAsync());
    }

    [Fact]
    public async Task Anonymizing_a_registration_removes_the_payment_actor_and_keeps_the_status()
    {
        await InitAsync();
        await using (var db = await Db.CreateDbContextAsync())
        {
            var ev = new Event { Name = "Workshop", Start = At(Monday, "13:00"), End = At(Monday, "15:00"), CreatedAt = Monday, ChangedAt = Monday };
            db.Events.Add(ev);
            await db.SaveChangesAsync();
            var registration = new EventRegistration { EventId = ev.Id, RegisteredAt = Monday, ScheduledAt = Monday };
            db.EventRegistrations.Add(registration);
            await db.SaveChangesAsync();
            db.Payments.Add(new Payment { EventRegistrationId = registration.Id, Status = PaymentStatus.Paid, At = Monday, ById = Assistant.Id });
            await db.SaveChangesAsync();
            Assert.Equal(1, await RegistrationAnonymizer.WithPersonalData(db, db.EventRegistrations).CountAsync());

            await using var tx = await db.Database.BeginTransactionAsync();
            Assert.Equal(1, await RegistrationAnonymizer.AnonymizeAsync(db, db.EventRegistrations, CancellationToken.None));
            await tx.CommitAsync();
        }

        await using var check = await Db.CreateDbContextAsync();
        var payment = await check.Payments.SingleAsync();
        Assert.Equal((PaymentStatus.Paid, (string?)null), (payment.Status, payment.ById));
        Assert.Equal(0, await RegistrationAnonymizer.WithPersonalData(check, check.EventRegistrations).CountAsync());
    }
}
