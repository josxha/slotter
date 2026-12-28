using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;
using Slotter.Payments;
using Slotter.Tests.Bookings;
using Slotter.Wallets;

namespace Slotter.Tests.Payments;

/// <summary>Awaiting payment, confirmation, deadline and expiry of bookings and registrations (payment-confirmation spec).</summary>
public sealed class PaymentConfirmationServiceTests : BookingTestBase
{
    private static readonly IReadOnlyDictionary<string, string?> NoAnswers = new Dictionary<string, string?>();

    private readonly WalletService _wallets;
    private readonly EventService _events;
    private readonly EventRegistrationService _registrations;
    private ApplicationUser _office = null!;
    private int _laser;

    private DateTime Tuesday => Monday.AddDays(1);

    public PaymentConfirmationServiceTests()
    {
        _wallets = Scope.ServiceProvider.GetRequiredService<WalletService>();
        _events = Scope.ServiceProvider.GetRequiredService<EventService>();
        _registrations = Scope.ServiceProvider.GetRequiredService<EventRegistrationService>();
    }

    private async Task SetUpAsync()
    {
        await InitAsync();
        _office = await F.CreateUserAsync("office");
        var role = (await F.Roles(Scope).SaveAsync(Admin, null, "Office", [Permissions.ManageWallets, Permissions.BookForOthers, Permissions.ViewBookings])).Id!;
        Assert.True((await F.Roles(Scope).AddMemberAsync(Admin, role, _office.Id)).Succeeded);
        // 12.00 per hour.
        _laser = await CreateResourceAsync("Laser cutter", r => r.Price = 12m);
        F.Time.SetLocal(At(Monday, "10:00"));
    }

    private async Task CreditAsync(ApplicationUser user, decimal amount) =>
        Assert.True((await _wallets.CreditAsync(P(_office), user.Id, amount, "Cash top-up")).Succeeded);

    private async Task<int> EventAsync(decimal fee = 20m) =>
        (await _events.SaveAsync(Admin, null, null, new EventInput("Workshop", null, At(Tuesday, "13:00"), At(Tuesday, "15:00"),
            null, fee, Assistant.Id, [], new EventRegistrationInput(true)), null)).Id!.Value;

    private async Task<EventRegistration> RegistrationAsync(int eventId, ApplicationUser user)
    {
        await using var db = await F.Services.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.EventRegistrations.AsNoTracking().SingleAsync(r => r.EventId == eventId && r.UserId == user.Id);
    }

    private static DateTime Utc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin"));

    [Fact]
    public async Task Booking_with_a_total_awaits_payment_for_the_default_deadline()
    {
        await SetUpAsync();

        var id = await BookAsync(Jdoe, At(Monday.AddDays(4), "13:00"), At(Monday.AddDays(4), "14:00"), _laser);

        var booking = (await LoadAsync(id))!;
        Assert.True(booking.IsAwaitingPayment);
        Assert.Equal(Utc(At(Tuesday, "10:00")), booking.PaymentDueAt);
        var mail = Assert.Single(F.Emails.Sent);
        Assert.Contains("Awaiting payment until", mail.TextBody);
        Assert.Contains("€12.00 open", mail.TextBody);
    }

    [Fact]
    public async Task Deadline_is_capped_at_the_start_and_moves_with_an_earlier_start()
    {
        await SetUpAsync();

        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), _laser);
        Assert.Equal(Utc(At(Monday, "13:00")), (await LoadAsync(id))!.PaymentDueAt);

        var later = await BookAsync(Jdoe, At(Tuesday, "15:00"), At(Tuesday, "16:00"), _laser);
        Assert.True((await ChangeAsync(Assistant, later, Request(Jdoe, At(Monday, "16:00"), At(Monday, "17:00"), _laser))).Succeeded);
        Assert.Equal(Utc(At(Monday, "16:00")), (await LoadAsync(later))!.PaymentDueAt);
    }

    [Fact]
    public async Task Free_booking_and_full_wallet_payment_are_confirmed_when_saved()
    {
        await SetUpAsync();
        var free = await CreateResourceAsync("Soldering station", r => r.Price = 0m);
        await CreditAsync(Jdoe, 20m);

        var freeId = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), free);
        var walletId = await BookAsync(Jdoe, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), _laser) with { UseWallet = true });

        Assert.All(new[] { (await LoadAsync(freeId))!, (await LoadAsync(walletId))! }, b =>
        {
            Assert.NotNull(b.ConfirmedAt);
            Assert.Null(b.PaymentDueAt);
        });
        Assert.DoesNotContain(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.Confirmed);
    }

    [Fact]
    public async Task Wallet_part_leaves_the_rest_awaiting_and_manual_payment_confirms_with_email_and_event()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 8m);
        var id = await BookAsync(Jdoe, Request(Jdoe, At(Monday.AddDays(4), "13:00"), At(Monday.AddDays(4), "14:00"), _laser) with { UseWallet = true });
        var summary = (await Bookings.GetMineAsync(P(Jdoe), false)).Single(b => b.Id == id);
        Assert.Equal((Utc(At(Tuesday, "10:00")), 4m), (summary.AwaitingUntil, summary.Open));

        F.Emails.Sent.Clear();
        F.Time.SetLocal(At(Monday, "11:00"));
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, true)).Succeeded);

        var booking = (await LoadAsync(id))!;
        Assert.Equal(Utc(At(Monday, "11:00")), booking.ConfirmedAt);
        Assert.False(booking.IsAwaitingPayment);
        Assert.Equal(EmailTypes.BookingConfirmed, Assert.Single(F.Emails.Sent).Type);
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.Confirmed);
        Assert.Equal("assistant", entry.ActorName);

        // Confirmed stays confirmed when the payment is marked as not paid again.
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, false)).Succeeded);
        Assert.NotNull((await LoadAsync(id))!.ConfirmedAt);
    }

    [Fact]
    public async Task Change_to_a_total_of_zero_confirms()
    {
        await SetUpAsync();
        var free = await CreateResourceAsync("Soldering station", r => r.Price = 0m);
        var id = await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), _laser);

        Assert.True((await ChangeAsync(Assistant, id, Request(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), free))).Succeeded);

        Assert.NotNull((await LoadAsync(id))!.ConfirmedAt);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.Confirmed);
    }

    [Fact]
    public async Task Awaiting_booking_holds_the_instance()
    {
        await SetUpAsync();
        await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), _laser);

        var result = await Bookings.CreateAsync(P(Anna), Request(Anna, At(Monday, "13:00"), At(Monday, "14:00"), _laser));

        Assert.Contains(result.Problems, p => p.Code == BookingProblemCode.Conflict);
    }

    [Fact]
    public async Task Expired_booking_is_cancelled_wallet_refunded_and_user_emailed()
    {
        await SetUpAsync();
        await CreditAsync(Jdoe, 8m);
        var id = await BookAsync(Jdoe, Request(Jdoe, At(Monday.AddDays(4), "13:00"), At(Monday.AddDays(4), "14:00"), _laser) with { UseWallet = true });
        F.Emails.Sent.Clear();

        F.Time.SetLocal(At(Tuesday, "09:59"));
        Assert.Equal(0, await Bookings.ExpireUnpaidAsync());
        F.Time.SetLocal(At(Tuesday, "10:00"));
        Assert.Equal(1, await Bookings.ExpireUnpaidAsync());

        var booking = (await LoadAsync(id))!;
        Assert.True(booking.IsCancelled);
        Assert.True(booking.ExpiredUnpaid);
        Assert.Null(booking.CancelledById);
        Assert.Equal(8m, await _wallets.BalanceAsync(Jdoe.Id));
        Assert.Equal(EmailTypes.BookingPaymentExpired, Assert.Single(F.Emails.Sent).Type);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Bookings.PaymentExpired);
        var summary = (await Bookings.GetMineAsync(P(Jdoe), true)).Single(b => b.Id == id);
        Assert.True(summary.ExpiredUnpaid);
        Assert.Null(summary.AwaitingUntil);
        Assert.Equal(0, await Bookings.ExpireUnpaidAsync());

        // The history names no deleted user, and a late payment is rejected instead of being recorded on the cancelled booking.
        var details = (await Bookings.GetAsync(P(Assistant), id))!;
        Assert.True(Assert.Single(details.History, h => h.Kind == BookingChangeKind.Cancelled).Automatic);
        Assert.False(details.CanSetPayment);
        Assert.Equal(BookingProblemCode.Cancelled, Assert.Single((await Bookings.SetPaidAsync(P(Assistant), id, true)).Problems).Code);
    }

    [Fact]
    public async Task All_bookings_filter_awaiting_payment()
    {
        await SetUpAsync();
        var awaiting = await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), _laser);
        var confirmed = await BookAsync(Anna, At(Tuesday, "15:00"), At(Tuesday, "16:00"), _laser);
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), confirmed, true)).Succeeded);

        var page = (await Bookings.GetAllAsync(P(_office), new BookingFilter(AwaitingPayment: true), 0, 25))!;

        Assert.Equal([awaiting], page.Items.Select(b => b.Id));
    }

    [Fact]
    public async Task Reminders_only_for_confirmed_bookings()
    {
        await SetUpAsync();
        var reminders = F.Services.GetRequiredService<BookingReminderService>();
        var awaiting = await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), _laser);
        var confirmed = await BookAsync(Anna, At(Tuesday, "15:00"), At(Tuesday, "16:00"), _laser);
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), confirmed, true)).Succeeded);
        F.Emails.Sent.Clear();

        F.Time.SetLocal(At(Monday, "16:00"));
        Assert.Equal(1, await reminders.SendDueAsync());

        Assert.Equal(["anna@example.org"], F.Emails.Sent.Where(m => m.Type == EmailTypes.BookingReminder).Select(m => m.To.Address));
        Assert.True((await LoadAsync(awaiting))!.IsAwaitingPayment);
    }

    [Fact]
    public async Task Registration_awaits_payment_and_wallet_payment_confirms()
    {
        await SetUpAsync();
        var ev = await EventAsync();

        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        var page = (await _registrations.GetPageAsync(P(Jdoe), ev))!;
        Assert.Equal((Utc(At(Tuesday, "10:00")), 20m), (page.Own!.AwaitingUntil, page.Own.Payment.Open));
        Assert.Contains("Awaiting payment until", Assert.Single(F.Emails.Sent, m => m.To.Address == "jdoe@example.org").TextBody);
        Assert.Equal(Utc(At(Tuesday, "10:00")), (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single().AwaitingUntil);
        Assert.Equal(Utc(At(Tuesday, "10:00")), (await _registrations.GetMineAsync(P(Jdoe), false)).Single().AwaitingUntil);

        await CreditAsync(Jdoe, 20m);
        F.Emails.Sent.Clear();
        Assert.True((await _registrations.PayFromWalletAsync(P(Jdoe), ev)).Succeeded);

        Assert.NotNull((await RegistrationAsync(ev, Jdoe)).ConfirmedAt);
        Assert.Null((await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.AwaitingUntil);
        Assert.Contains(F.Emails.Sent, m => m.Type == EmailTypes.EventRegistrationConfirmed);
        var entry = Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.RegistrationConfirmed);
        Assert.Equal("jdoe", entry.ActorName);
    }

    [Fact]
    public async Task Registration_marked_paid_by_staff_confirms()
    {
        await SetUpAsync();
        var ev = await EventAsync();
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        var participant = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single();

        Assert.True((await _registrations.SetPaidAsync(Admin, participant.RegistrationId, true)).Succeeded);

        Assert.NotNull((await RegistrationAsync(ev, Jdoe)).ConfirmedAt);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.RegistrationConfirmed);
    }

    [Fact]
    public async Task Free_registration_is_confirmed_when_saved()
    {
        await SetUpAsync();
        var ev = await EventAsync(fee: 0m);

        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);

        var registration = await RegistrationAsync(ev, Jdoe);
        Assert.NotNull(registration.ConfirmedAt);
        Assert.Null(registration.PaymentDueAt);
    }

    [Fact]
    public async Task Expired_registration_is_cancelled_frees_the_place_and_emails_the_user()
    {
        await SetUpAsync();
        var ev = await EventAsync();
        Assert.True((await _registrations.RegisterAsync(P(Jdoe), ev, NoAnswers, true)).Succeeded);
        F.Emails.Sent.Clear();

        F.Time.SetLocal(At(Tuesday, "10:01"));
        Assert.Equal(1, await _registrations.ExpireUnpaidAsync());

        var registration = await RegistrationAsync(ev, Jdoe);
        Assert.Equal(EventRegistrationStatus.Cancelled, registration.Status);
        Assert.True(registration.ExpiredUnpaid);
        Assert.True((await _registrations.GetPageAsync(P(Jdoe), ev))!.Own!.ExpiredUnpaid);
        Assert.Equal(EmailTypes.EventRegistrationPaymentExpired, Assert.Single(F.Emails.Sent, m => m.To.Address == "jdoe@example.org").Type);
        Assert.Single(await F.EventsAsync(), e => e.Type == EventTypes.Resources.RegistrationPaymentExpired);
        Assert.Equal(0, await _registrations.ExpireUnpaidAsync());

        var participant = (await _registrations.GetPageAsync(Admin, ev))!.Participants.Single();
        Assert.Equal("not paid in time", participant.CancellationReason);
        Assert.Equal("not paid in time", (await _registrations.GetMineAsync(P(Jdoe), true)).Single().CancellationReason);
        Assert.Equal(RegistrationProblemCode.NotRegistered,
            Assert.Single((await _registrations.SetPaidAsync(Admin, participant.RegistrationId, true)).Problems).Code);
    }
}
