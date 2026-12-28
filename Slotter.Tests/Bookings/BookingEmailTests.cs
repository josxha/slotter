using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Email;

namespace Slotter.Tests.Bookings;

public sealed class BookingEmailTests() : BookingTestBase
{
    private BookingReminderService Reminders => F.Services.GetRequiredService<BookingReminderService>();

    private DateTime Tuesday => Monday.AddDays(1);

    private static string English(DateTime start, DateTime end)
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("en");
            return BookingFormat.Interval(start, end);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public async Task Confirmation_for_oneself()
    {
        await InitAsync();
        var material = await CreateOptionAsync("Material", new ResourceOptionValue { Name = "PLA", Price = 0.5m });
        var printer = await CreateResourceAsync("Prusa MK4", r =>
        {
            r.Price = 1m;
            r.Options.Add(new ResourceOptionAssignment { OptionId = material.Id });
        });

        var id = await BookAsync(Jdoe, new BookingRequest(Jdoe.Id, At(Monday, "13:00"), At(Monday, "14:30"), printer, [material.Values[0].Id],
            "<b>first</b> print"));

        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.BookingConfirmation, "jdoe@example.org"), (mail.Type, mail.To.Address));
        Assert.Equal($"Booking saved: {English(At(Monday, "13:00"), At(Monday, "14:30"))}", mail.Subject);
        Assert.Contains("Prusa MK4 (Material: PLA)", mail.TextBody);
        Assert.Contains("Total: €2.25", mail.TextBody);
        Assert.Contains("Note: <b>first</b> print", mail.TextBody);
        Assert.Contains("&lt;b&gt;first&lt;/b&gt; print", mail.HtmlBody);
        Assert.Contains($"https://slotter.example.org/bookings/{id}", mail.TextBody);
        Assert.DoesNotContain("Booked by", mail.TextBody);
    }

    [Fact]
    public async Task Booked_by_someone_else_with_attributes()
    {
        await InitAsync();
        F.Bookings.Attributes = BookingAttributeRulesTests.Definitions();
        var laser = await CreateResourceAsync("Laser cutter");

        await BookAsync(Assistant, Request(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser) with
        {
            Attributes = new Dictionary<string, string?> { ["terms"] = "true", ["paid-via"] = "cost-center" },
        });

        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal("jdoe@example.org", mail.To.Address);
        Assert.Contains("Booked by: Sam Assistant (assistant)", mail.TextBody);
        Assert.Contains("I accept the terms of use: Yes", mail.TextBody);
        Assert.Contains("Paid via: Cost center", mail.TextBody);
    }

    [Fact]
    public async Task Delivery_fails_or_email_disabled_booking_exists()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 2);
        F.Emails.Succeed = false;
        var failed = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        F.Emails.Succeed = true;
        F.Email.Enabled = false;
        var disabled = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        Assert.NotNull(await LoadAsync(failed));
        Assert.NotNull(await LoadAsync(disabled));
        Assert.Empty(F.Emails.Sent);
    }

    [Fact]
    public async Task Email_disabled_renders_nothing_even_without_a_valid_public_url()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        F.Email.Enabled = false;
        F.App.PublicUrl = "not a url";

        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        Assert.NotNull(await LoadAsync(id));
        Assert.Empty(F.Emails.Sent);
    }

    [Fact]
    public async Task Error_while_rendering_the_email_does_not_fail_the_booking()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        F.App.PublicUrl = "not a url";

        var id = await BookAsync(Jdoe, At(Monday, "13:00"), At(Monday, "14:00"), laser);

        Assert.NotNull(await LoadAsync(id));
        Assert.Empty(F.Emails.Sent);
    }

    [Fact]
    public async Task Cancelled_and_changed_by_staff()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var id = await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);

        Assert.True((await ChangeAsync(Assistant, id, Request(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "15:00"), laser))).Succeeded);
        Assert.True((await Bookings.CancelAsync(P(Assistant), id)).Succeeded);

        Assert.Equal([EmailTypes.BookingConfirmation, EmailTypes.BookingChanged, EmailTypes.BookingCancelled], F.Emails.Sent.Select(m => m.Type));
        Assert.Contains("Changed by: Sam Assistant (assistant)", F.Emails.Sent[1].TextBody);
        Assert.Contains(English(At(Tuesday, "13:00"), At(Tuesday, "15:00")), F.Emails.Sent[1].TextBody);
        Assert.Contains("Cancelled by: Sam Assistant (assistant)", F.Emails.Sent[2].TextBody);
        Assert.All(F.Emails.Sent, m => Assert.Equal("jdoe@example.org", m.To.Address));
    }

    [Fact]
    public async Task German_booking_gets_german_confirmation_and_reminder()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var ui = CultureInfo.CurrentUICulture;
        int id;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("de");
            id = await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        }
        finally
        {
            CultureInfo.CurrentUICulture = ui;
        }

        // Reminders only for confirmed bookings.
        Assert.True((await Bookings.SetPaidAsync(P(Assistant), id, true)).Succeeded);
        F.Emails.Sent.RemoveAll(m => m.Type == EmailTypes.BookingConfirmed);
        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());

        Assert.Equal(["Buchung gespeichert: Dienstag, 5. Januar 2027, 13:00–14:00", "Erinnerung: Buchung Dienstag, 5. Januar 2027, 13:00–14:00"],
            F.Emails.Sent.Select(m => m.Subject));
        Assert.Contains("Gesamt: 5,00 €", F.Emails.Sent[1].TextBody);
    }

    [Fact]
    public async Task Preferred_culture_of_the_recipient_wins_over_the_booking_culture()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Price = 0m);
        await PreferAsync(Jdoe, "en");

        var id = await InCultureAsync("de", () => BookAsync(Assistant, Request(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser)));
        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());

        Assert.Equal("de", (await LoadAsync(id))!.Culture);
        Assert.Equal([$"Booking saved: {English(At(Tuesday, "13:00"), At(Tuesday, "14:00"))}",
            $"Reminder: booking {English(At(Tuesday, "13:00"), At(Tuesday, "14:00"))}"], F.Emails.Sent.Select(m => m.Subject));
        Assert.Contains("Booked by: Sam Assistant (assistant)", F.Emails.Sent[0].TextBody);
    }

    [Fact]
    public async Task Reminder_the_day_before_once()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Price = 0m);
        await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        F.Emails.Sent.Clear();

        F.Time.SetLocal(At(Monday, "12:59"));
        Assert.Equal(0, await Reminders.SendDueAsync());
        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());
        F.Time.SetLocal(At(Monday, "13:01"));
        Assert.Equal(0, await Reminders.SendDueAsync());

        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal((EmailTypes.BookingReminder, "jdoe@example.org"), (mail.Type, mail.To.Address));
    }

    [Fact]
    public async Task Booked_shortly_before_the_start_gets_no_reminder()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        F.Time.SetLocal(At(Monday, "13:00"));
        await BookAsync(Jdoe, At(Monday, "15:00"), At(Monday, "16:00"), laser);

        F.Time.SetLocal(At(Monday, "14:00"));
        Assert.Equal(0, await Reminders.SendDueAsync());
    }

    [Fact]
    public async Task Reminder_switched_off_or_booking_cancelled()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Instances = 2);
        await BookAsync(Jdoe, Request(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser) with { SendReminder = false });
        var cancelled = await BookAsync(Anna, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        Assert.True((await Bookings.CancelAsync(P(Anna), cancelled)).Succeeded);

        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(0, await Reminders.SendDueAsync());
    }

    [Fact]
    public async Task Server_was_down_at_the_reminder_time()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Price = 0m);
        await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);

        F.Time.SetLocal(At(Monday, "14:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());
    }

    [Fact]
    public async Task Reminders_due_while_email_was_disabled_are_not_sent_later()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Price = 0m);
        await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        F.Email.Enabled = false;

        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());
        F.Email.Enabled = true;
        F.Time.SetLocal(At(Monday, "13:05"));
        Assert.Equal(0, await Reminders.SendDueAsync());

        Assert.DoesNotContain(F.Emails.Sent, m => m.Type == EmailTypes.BookingReminder);
    }

    [Fact]
    public async Task Start_moved_reminder_is_sent_again()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => r.Price = 0m);
        var id = await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());

        F.Time.SetLocal(At(Monday, "15:00"));
        var thursday = Monday.AddDays(3);
        Assert.True((await ChangeAsync(Assistant, id, Request(Jdoe, At(thursday, "13:00"), At(thursday, "14:00"), laser))).Succeeded);

        F.Time.SetLocal(At(thursday.AddDays(-1), "12:59"));
        Assert.Equal(0, await Reminders.SendDueAsync());
        F.Time.SetLocal(At(thursday.AddDays(-1), "13:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());
    }

    [Fact]
    public async Task Lead_time_zero_disables_reminders()
    {
        await InitAsync();
        F.Bookings.ReminderLeadMinutes = 0;
        var laser = await CreateResourceAsync("Laser cutter");
        await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);

        F.Time.SetLocal(At(Tuesday, "12:00"));
        Assert.Equal(0, await Reminders.SendDueAsync());
    }

    [Fact]
    public async Task Change_or_cancel_during_a_reminder_send_is_not_overwritten()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter", r => (r.Instances, r.Price) = (2, 0m));
        var moved = await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        var cancelled = await BookAsync(Anna, At(Tuesday, "13:30"), At(Tuesday, "14:30"), laser);
        F.Emails.Sent.Clear();
        F.Time.SetLocal(At(Monday, "14:00"));
        var thursday = Monday.AddDays(3);
        F.Emails.OnSend = async _ =>
        {
            F.Emails.OnSend = null;
            Assert.True((await ChangeAsync(Assistant, moved, Request(Jdoe, At(thursday, "13:00"), At(thursday, "14:00"), laser))).Succeeded);
            Assert.True((await Bookings.CancelAsync(P(Assistant), cancelled)).Succeeded);
        };

        Assert.Equal(1, await Reminders.SendDueAsync());

        Assert.Null((await LoadAsync(moved))!.ReminderSentAt);
        Assert.Null((await LoadAsync(cancelled))!.ReminderSentAt);
        Assert.Equal([EmailTypes.BookingChanged, EmailTypes.BookingCancelled, EmailTypes.BookingReminder], F.Emails.Sent.Select(m => m.Type));
        F.Time.SetLocal(At(thursday.AddDays(-1), "13:00"));
        Assert.Equal(1, await Reminders.SendDueAsync());
    }

    [Fact]
    public async Task Lead_time_is_read_on_every_run()
    {
        await InitAsync();
        F.Bookings.ReminderLeadMinutes = 0;
        var laser = await CreateResourceAsync("Laser cutter", r => r.Price = 0m);
        await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        F.Time.SetLocal(At(Monday, "13:00"));
        Assert.Equal(0, await Reminders.SendDueAsync());

        F.Bookings.ReminderLeadMinutes = 1440;

        Assert.Equal(1, await Reminders.SendDueAsync());
    }

    [Fact]
    public async Task Deleting_a_resource_notifies_users_of_upcoming_bookings()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        var printer = await CreateResourceAsync("Prusa MK4");
        var ended = await BookAsync(Ben, At(Monday, "13:00"), At(Monday, "14:00"), laser);
        await BookAsync(Jdoe, At(Tuesday, "13:00"), At(Tuesday, "14:00"), laser);
        var other = await BookAsync(Anna, At(Tuesday, "13:00"), At(Tuesday, "14:00"), printer);
        var cancelled = await BookAsync(Ben, At(Tuesday, "16:00"), At(Tuesday, "17:00"), laser);
        Assert.True((await Bookings.CancelAsync(P(AdminUser), cancelled)).Succeeded);
        F.Time.SetLocal(At(Monday, "15:00"));
        F.Emails.Sent.Clear();

        Assert.True((await Bookings.DeleteResourceAsync(Admin, laser)).Succeeded);

        var mail = Assert.Single(F.Emails.Sent);
        Assert.Equal(("jdoe@example.org", EmailTypes.BookingCancelled), (mail.To.Address, mail.Type));
        Assert.Contains("Laser cutter", mail.TextBody);
        Assert.Equal("Prusa MK4", (await LoadAsync(other))!.ResourceName);
        Assert.Null(await LoadAsync(ended));
    }
}
