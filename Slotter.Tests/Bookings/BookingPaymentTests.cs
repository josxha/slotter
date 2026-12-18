using Slotter.Bookings;
using Slotter.EventLog;
using Slotter.Payments;

namespace Slotter.Tests.Bookings;

public sealed class BookingPaymentTests : BookingTestBase
{
    private async Task<(int Paid, int Free)> BookPaidAndFreeAsync()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.PricePerHour = 12m);
        var printer = await CreateResourceAsync("Prusa MK4", r => r.PricePerHour = 0m);
        return (await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser),
            await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), printer));
    }

    [Fact]
    public async Task New_booking_with_a_total_is_not_paid_free_booking_has_no_status()
    {
        var (paid, free) = await BookPaidAndFreeAsync();

        var details = (await Bookings.GetAsync(P(Assistant), paid))!;
        Assert.Equal(new BookingPayment(PaymentStatus.NotPaid, null, null), details.Payment);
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
        var change = Assert.Single(details.History[0].Fields);
        Assert.Equal(BookingFields.Payment, change.Field);
        Assert.Equal(["NotPaid"], change.Before);
        Assert.Equal(["Paid"], change.After);
        var entry = (await F.EventsAsync()).Single(e => e.Type == EventTypes.Bookings.PaymentChanged);
        Assert.Equal(("assistant", "Paid"), (entry.ActorName, entry.Details[EventDetailKeys.Payment]));

        Assert.True((await Bookings.SetPaidAsync(P(Assistant), paid, false)).Succeeded);
        Assert.Equal(PaymentStatus.NotPaid, (await Bookings.GetAsync(P(Assistant), paid))!.Payment!.Status);
        Assert.Equal(2, (await F.EventsAsync()).Count(e => e.Type == EventTypes.Bookings.PaymentChanged));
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
        var unpaid = await BookAsync(Anna, At(Monday, "15:00"), At(Monday, "16:00"), (await LoadAsync(paid))!.Items.Single().ResourceId);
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
}
