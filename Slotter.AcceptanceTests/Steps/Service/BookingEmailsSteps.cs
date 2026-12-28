using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.BlockedTimes;
using Slotter.Bookables;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Events;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Booking emails through <see cref="BookingService"/> and <see cref="BookingReminderService"/>. Users hold "Book resources";
/// "assistant" and "staff" hold "Book for others", "View bookings" and "Manage blocks". Bookings are of "Laser cutter" on
/// Monday 13:00–14:00 unless a step names a time; "Monday" is today (09:00), lead time is the default 1440 minutes.
/// </summary>
[Binding]
[Scope(Feature = "booking-emails")]
public sealed class BookingEmailsSteps(SlotterDriver driver, ServiceSteps service)
{
    private BookingResult? _result;
    private readonly List<int> _bookings = [];
    private readonly List<string> _remindersBefore = [];

    private async Task UserAsync(string userName)
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, userName is "assistant" or "staff"
                ? [Permissions.BookForOthers, Permissions.ViewBookings, Permissions.ManageBlockedTimes, Permissions.BookResources]
                : [Permissions.BookResources], act: false);
        }
    }

    private async Task<BookingResult> BookAsync(string userName, DateTime start, DateTime end, string resource = "Laser cutter",
        IReadOnlyList<int>? values = null, string? actor = null, bool reminder = true)
    {
        await UserAsync(userName);
        await UserAsync(actor ?? userName);
        // Free, so the booking is confirmed when saved and gets reminders (payment-confirmation).
        var resourceId = await driver.CreateResourceAsync(resource, configure: r => r.Price = 0m);
        var request = new BookingRequest(driver.User(userName).Id, start, end, resourceId, values ?? [], SendReminder: reminder);
        _result = await driver.WithAsync<BookingService, BookingResult>(s => s.CreateAsync(driver.Principal(actor ?? userName), request));
        Assert.True(_result.Succeeded, string.Join(", ", _result.Problems));
        _bookings.Add(_result.Id!.Value);
        return _result;
    }

    private IEnumerable<EmailMessage> MailsTo(string userName, string type) =>
        driver.Server.Emails.Sent.Where(m => m.To.Address == $"{userName}@example.org" && m.Type == type);

    private async Task SendRemindersAsync() =>
        await driver.Server.Services.GetServices<IHostedService>().OfType<BookingReminderService>().Single().SendDueAsync();

    private async Task RemindAtAsync(DateTime local)
    {
        driver.Server.SetLocal(local);
        await SendRemindersAsync();
    }

    private static string Interval(DateTime start, DateTime end) => ServiceSteps.InEnglish(() => BookingFormat.Interval(start, end));

    private List<EmailMessage> Reminders() => [.. driver.Server.Emails.Sent.Where(m => m.Type == EmailTypes.BookingReminder)];

    // --- Confirmation ---

    [When(@"^""(\w+)"" books ""([^""]+)"" with ""(\w+)"" Monday (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task BooksWithValue(string userName, string resource, string value, string start, string end)
    {
        var option = await driver.OptionAsync("Material", new ResourceOptionValue { Name = value, Price = 0.5m, PriceMode = PriceMode.Adds });
        await driver.CreateResourceAsync(resource, configure: r => r.Options = [new ResourceOptionAssignment { OptionId = option }]);
        await using var db = await driver.DbAsync();
        var valueId = db.ResourceOptionValues.Single(v => v.OptionId == option && v.Name == value).Id;
        await BookAsync(userName, service.At(start), service.At(end), resource, [valueId]);
    }

    [Then(@"^""(\w+)"" receives an email naming ""([^""]+)"", ""(\w+)"", the interval, the price and a link to the booking$")]
    public void ConfirmationContent(string userName, string resource, string value)
    {
        var mail = Assert.Single(MailsTo(userName, EmailTypes.BookingConfirmation));
        Assert.Contains(resource, mail.TextBody);
        Assert.Contains(value, mail.TextBody);
        Assert.Contains(Interval(service.At("13:00"), service.At("14:30")), mail.TextBody);
        // 1.5 hours at 5.00 plus 0.50 for the value.
        Assert.Contains(8.25m.ToString("N2", CultureInfo.GetCultureInfo("en")), mail.TextBody);
        Assert.Contains($"https://slotter.example.org/bookings/{_bookings.Single()}", mail.TextBody);
    }

    [When(@"^""(\w+)"" books ""([^""]+)"" for ""(\w+)""$")]
    public Task BooksFor(string actor, string resource, string userName) =>
        BookAsync(userName, driver.Day(0, 13), driver.Day(0, 14), resource, actor: actor);

    [Then(@"^the email to ""(\w+)"" states that ""(\w+)"" made the booking$")]
    public void StatesBooker(string userName, string actor)
    {
        var mail = Assert.Single(MailsTo(userName, EmailTypes.BookingConfirmation));
        Assert.Contains($"{SlotterDriver.TextIn("en", "Email_BookingConfirmation_ActedBy")}: {actor}", mail.TextBody);
    }

    // --- Delivery ---

    [Given(@"^the SMTP server is not reachable$")]
    public void Unreachable()
    {
        driver.UseSmtp = true;
        driver.Configure("Email:Port", "1");
        driver.Configure("Email:TimeoutSeconds", "2");
    }

    [When(@"^""(\w+)"" books ""([^""]+)""$")]
    public Task Books(string userName, string resource) => BookAsync(userName, driver.Day(0, 13), driver.Day(0, 14), resource);

    [Then(@"^the booking exists and an event ""email could not be sent"" with type ""(\w+)"" is recorded$")]
    public async Task DeliveryFailed(string type)
    {
        Assert.True(_result!.Succeeded);
        var entry = Assert.Single(await service.EventEntriesAsync(), e => e.Type == EventTypes.Email.DeliveryFailed);
        Assert.Equal(type, entry.Details[EventDetailKeys.EmailType]);
    }

    [Given(@"^`Email:Enabled` is false$")]
    public void Disabled()
    {
        driver.UseSmtp = true;
        driver.Configure("Email:Enabled", "false");
        driver.Configure("Email:Port", "1");
    }

    [When(@"^""(\w+)"" books$")]
    public Task BooksDefault(string userName) => BookAsync(userName, driver.Day(0, 13), driver.Day(0, 14));

    [Then(@"^the booking is saved and no email is sent$")]
    public async Task NoEmail()
    {
        Assert.True(_result!.Succeeded);
        // Sending to the unreachable port would record a failed delivery.
        Assert.DoesNotContain(await service.EventEntriesAsync(), e => e.Category == EventCategory.Email);
        Assert.Empty(driver.Server.Emails.Sent);
    }

    // --- Reminders ---

    [Given(@"^lead time 1440 and a booking with reminder for Tuesday (\d\d:\d\d), created Monday 09:00$")]
    public Task BookingTuesday(string start) => BookAsync("jdoe", service.At(start, 1), service.At(start, 1).AddHours(1));

    [When(@"^it is Monday (\d\d:\d\d)$")]
    public Task ItIs(string time) => RemindAtAsync(service.At(time));

    [Then(@"^the user receives a reminder for the booking, and no further reminder later$")]
    public async Task OneReminder()
    {
        Assert.Single(MailsTo("jdoe", EmailTypes.BookingReminder));
        await RemindAtAsync(service.At("15:00"));
        await RemindAtAsync(service.At("12:59", 1));
        Assert.Single(MailsTo("jdoe", EmailTypes.BookingReminder));
    }

    [Given(@"^lead time 1440$")]
    public void LeadTime() => driver.Configure("Bookings:ReminderLeadMinutes", "1440");

    [When(@"^""(\w+)"" books Monday (\d\d:\d\d) at Monday (\d\d:\d\d)$")]
    public async Task BooksShortly(string userName, string start, string at)
    {
        driver.Server.SetLocal(service.At(at));
        await BookAsync(userName, service.At(start), service.At(start).AddHours(1));
        await SendRemindersAsync();
        await RemindAtAsync(service.At(start).AddMinutes(-1));
    }

    [Then(@"^no reminder is sent$")]
    public void NoReminder() => Assert.Empty(Reminders());

    [Given(@"^a booking with ""send reminder"" off$")]
    public Task ReminderOff() => BookAsync("jdoe", driver.Day(1, 13), driver.Day(1, 14), reminder: false);

    [When(@"^its reminder time is reached$")]
    public Task ReminderTime() => RemindAtAsync(driver.Day(0, 13));

    [Given(@"^two bookings are due for a reminder$")]
    public async Task TwoDue()
    {
        await BookAsync("jdoe", driver.Day(1, 13), driver.Day(1, 14));
        await BookAsync("anna", driver.Day(1, 13), driver.Day(1, 14), "Prusa MK4");
        driver.Server.SetLocal(driver.Day(0, 13));
    }

    [When(@"^staff cancel the second booking while the reminder for the first is sent$")]
    public async Task CancelWhileSending()
    {
        await UserAsync("staff");
        var first = _bookings[0];
        var second = _bookings[1];
        driver.Server.Emails.OnSend = async message =>
        {
            driver.Server.Emails.OnSend = null;
            Assert.Equal("jdoe@example.org", message.To.Address);
            var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CancelAsync(driver.Principal("staff"), second));
            Assert.True(result.Succeeded, string.Join(", ", result.Problems));
        };
        await SendRemindersAsync();
        Assert.Contains(first, _bookings);
    }

    [Then(@"^no reminder is sent for the second booking$")]
    public void NoSecondReminder()
    {
        Assert.Single(MailsTo("jdoe", EmailTypes.BookingReminder));
        Assert.Empty(MailsTo("anna", EmailTypes.BookingReminder));
    }

    [Given(@"^a booking for Tuesday (\d\d:\d\d) with lead time 1440 and the application stopped Monday 12:00–14:00$")]
    public Task Stopped(string start) => BookAsync("jdoe", service.At(start, 1), service.At(start, 1).AddHours(1));

    /// <summary>The reminder service checks for due reminders when it starts, then every minute; its first check runs here.</summary>
    [When(@"^the application starts Monday (\d\d:\d\d)$")]
    public Task StartsAt(string time) => RemindAtAsync(service.At(time));

    [Then(@"^the reminder is sent within one minute$")]
    public void SentWithinMinute() => Assert.Single(MailsTo("jdoe", EmailTypes.BookingReminder));

    // --- Language ---

    [Given(@"^""(\w+)"" has no preferred language$")]
    public async Task NoPreferredLanguage(string userName)
    {
        await UserAsync(userName);
        await driver.SetPreferredCultureAsync(userName, null);
    }

    [Given(@"^""(\w+)"" has the preferred language (English|German)$")]
    public async Task PreferredLanguage(string userName, string language)
    {
        await UserAsync(userName);
        await driver.SetPreferredCultureAsync(userName, SlotterDriver.CultureOf(language));
    }

    [When(@"^the reminder is sent$")]
    public Task ReminderSent() => RemindAtAsync(driver.Day(0, 13));

    [Then(@"^the reminder is (English|German)$")]
    public void ReminderIn(string language) => EmailLanguage.Expect(Assert.Single(Reminders()), language);

    [Given(@"^""(\w+)"" books with German UI$")]
    public async Task BooksGerman(string userName)
    {
        var culture = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de");
        try
        {
            await BookAsync(userName, driver.Day(1, 13), driver.Day(1, 14));
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [When(@"^the confirmation and later the reminder are sent$")]
    public Task ConfirmationAndReminder() => RemindAtAsync(driver.Day(0, 13));

    [Then(@"^both are in German$")]
    public void BothGerman()
    {
        foreach (var type in new[] { EmailTypes.BookingConfirmation, EmailTypes.BookingReminder })
        {
            var mail = Assert.Single(MailsTo("jdoe", type));
            var german = SlotterDriver.TextIn("de", $"Email_{type}_Subject").Split('{')[0];
            Assert.NotEqual(german, SlotterDriver.TextIn("en", $"Email_{type}_Subject").Split('{')[0]);
            Assert.StartsWith(german, mail.Subject);
        }
    }

    // --- Cancellation and change by staff ---

    [When(@"^""(\w+)"" cancels the booking of ""(\w+)""$")]
    public async Task Cancels(string actor, string userName)
    {
        await BookAsync(userName, driver.Day(1, 13), driver.Day(1, 14));
        await UserAsync(actor);
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.CancelAsync(driver.Principal(actor), _bookings.Single()));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [Then(@"^""(\w+)"" receives an email that ""(\w+)"" cancelled the booking$")]
    public void CancelledEmail(string userName, string actor)
    {
        var mail = Assert.Single(MailsTo(userName, EmailTypes.BookingCancelled));
        Assert.Contains($"{SlotterDriver.TextIn("en", "Email_BookingCancelled_ActedBy")}: {actor}", mail.TextBody);
    }

    private int? _blockId;

    [Given(@"^the booking of ""(\w+)"" conflicts with a block for ""([^""]+)"" with reason ""([^""]+)""$")]
    public async Task ConflictsWithBlock(string userName, string resource, string reason)
    {
        await BookAsync(userName, driver.Day(2, 13), driver.Day(2, 14), resource);
        _blockId = await driver.CreateBlockedTimeAsync([resource], driver.Day(0, 8), driver.Day(4, 18), reason);
    }

    [When(@"^""(\w+)"" cancels it from the block$")]
    public async Task CancelsFromBlock(string actor)
    {
        await UserAsync(actor);
        var result = await driver.WithAsync<BlockedTimeService, BlockedTimeResult>(s =>
            s.CancelConflictingAsync(driver.Principal(actor), _blockId!.Value, _bookings.Single()));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems.Select(p => p.Code)));
    }

    [Then(@"^""(\w+)"" receives an email that ""(\w+)"" cancelled the booking, with the period and ""([^""]+)""$")]
    public void BlockedCancelEmail(string userName, string actor, string reason)
    {
        CancelledEmail(userName, actor);
        var mail = MailsTo(userName, EmailTypes.BookingCancelled).Single();
        Assert.Contains(Interval(driver.Day(0, 8), driver.Day(4, 18)), mail.TextBody);
        Assert.Contains(reason, mail.TextBody);
    }

    [Given(@"^a booking for Tuesday (\d\d:\d\d) whose reminder was sent Monday (\d\d:\d\d)$")]
    public async Task ReminderSent(string start, string at)
    {
        await BookAsync("jdoe", service.At(start, 1), service.At(start, 1).AddHours(1));
        await RemindAtAsync(service.At(at));
        Assert.Single(Reminders());
    }

    [When(@"^""(\w+)"" moves it Monday (\d\d:\d\d) to Thursday (\d\d:\d\d)$")]
    public async Task Moves(string actor, string at, string start)
    {
        await UserAsync(actor);
        driver.Server.SetLocal(service.At(at));
        var id = _bookings.Single();
        var current = (await driver.WithAsync<BookingService, BookingDetails?>(async s => await s.GetAsync(await driver.AdministratorAsync(), id)))!.Booking;
        var request = new BookingRequest(current.UserId!, service.At(start, 3), service.At(start, 3).AddHours(1), driver.Resource("Laser cutter"), []);
        var result = await driver.WithAsync<BookingService, BookingResult>(s => s.ChangeAsync(driver.Principal(actor), id, current.ChangedAt, request));
        Assert.True(result.Succeeded, string.Join(", ", result.Problems));
    }

    [Then(@"^a reminder is sent Wednesday (\d\d:\d\d)$")]
    public async Task SentWednesday(string time)
    {
        await RemindAtAsync(service.At(time, 2).AddMinutes(-1));
        Assert.Single(Reminders());
        await RemindAtAsync(service.At(time, 2));
        Assert.Equal(2, Reminders().Count);
    }

    // --- Events ---

    [When(@"^""admin"" saves an event using ""([^""]+)"" with responsible ""(\w+)""$")]
    public async Task SavesEvent(string resource, string responsible)
    {
        var id = await driver.CreateResourceAsync(resource);
        await driver.CreateUserAsync(responsible, [Permissions.ManageEvents, Permissions.BookResources], act: false);
        await driver.CreateEventAsync(new EventInput("Laser cutter introduction", null, driver.Day(1, 13), driver.Day(1, 14), null, null,
            driver.User(responsible).Id, [new EventResourceInput(id, EventResourceMode.Use, null)], new EventRegistrationInput(false)));
    }

    [Then(@"^""(\w+)"" receives the event email and no booking confirmation$")]
    public void EventEmailOnly(string userName)
    {
        Assert.Single(MailsTo(userName, EmailTypes.EventAssigned));
        Assert.DoesNotContain(driver.Server.Emails.Sent, m => m.Type == EmailTypes.BookingConfirmation);
    }
}
