using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Authorization;
using Slotter.Bookings;
using Slotter.Email;
using Slotter.Events;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Email templates through <see cref="EmailTemplateService"/> and the emails of <see cref="BookingService"/> and the event service.
/// The administrator saves templates. Bookings are of "Laser cutter" on Tuesday 13:00–14:00 (tomorrow), so the reminder is due
/// today 13:00; users hold "Book resources" and get <c>{userName}@example.org</c>.
/// </summary>
[Binding]
[Scope(Feature = "email-templates")]
public sealed class EmailTemplatesSteps(SlotterDriver driver, ServiceSteps service, EmailTemplateSteps templates)
{
    private List<EmailTemplateIssue> _issues = [];
    private string? _user;
    private int? _booking;

    private DateTime Start => driver.Day(1, 13);

    private DateTime End => driver.Day(1, 14);

    private async Task BookAsync(string userName, string culture = "en", string resource = "Laser cutter")
    {
        if (!driver.HasUser(userName))
        {
            await driver.CreateUserAsync(userName, [Permissions.BookResources], act: false);
        }

        // Free, so the booking is confirmed when saved and gets reminders (payment-confirmation).
        await driver.CreateResourceAsync(resource, configure: r => r.Price = 0m);
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            _booking = await driver.BookAsync(userName, resource, Start, End);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }

        _user = userName;
    }

    private EmailMessage MailTo(string userName, string type) =>
        Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == $"{userName}@example.org" && m.Type == type);

    private EmailMessage Confirmation() => MailTo(_user!, EmailTypes.BookingConfirmation);

    private static string Interval(DateTime start, DateTime end, string culture)
    {
        var (c, ui) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            return BookingFormat.Interval(start, end);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = (c, ui);
        }
    }

    private async Task<int> StoredCountAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.EmailTemplates.CountAsync();
    }

    private async Task<string> StoredBodyAsync()
    {
        await using var db = await driver.DbAsync();
        return await db.EmailTemplates.Select(t => t.BodyHtml).SingleAsync();
    }

    // --- Templates per type and language ---

    [Given(@"^the German template of ""([^""]+)"" is customized with subject ""([^""]+)""$")]
    public Task GermanSubject(string name, string subject) => templates.CustomizeAsync(EmailTemplateSteps.TypeOf(name), "de", subject);

    [Given(@"^only the German template of ""([^""]+)"" is customized$")]
    public Task OnlyGerman(string name) => templates.CustomizeAsync(EmailTemplateSteps.TypeOf(name), "de", "Nur Deutsch {Interval}");

    [When(@"^""(\w+)"" books with (English|German) UI$")]
    public Task BooksWithUi(string userName, string language) => BookAsync(userName, EmailTemplateSteps.CultureOf(language));

    [Then(@"^the confirmation email has the subject ""([^""]+)"" followed by the interval$")]
    public void SubjectFollowedByInterval(string subject) =>
        Assert.Equal($"{subject} {Interval(Start, End, "de")}", Confirmation().Subject);

    [Then(@"^the confirmation email has the default English subject$")]
    public async Task DefaultEnglishSubject()
    {
        var subject = (await templates.DefaultAsync(EmailTypes.BookingConfirmation, "en")).Subject;
        Assert.Equal(subject.Replace("{Interval}", Interval(Start, End, "en")), Confirmation().Subject);
    }

    // --- Body formatting ---

    [When(@"^a template body containing a script element and a bold ""([^""]+)"" is saved$")]
    public async Task ScriptAndBold(string text) =>
        _issues = await templates.SaveAsync(EmailTypes.BookingConfirmation, "en",
            body: $"<p><strong>{text}</strong></p><script>alert(1)</script>");

    [Then(@"^the stored body contains the bold ""([^""]+)"" and no script$")]
    public async Task BoldNoScript(string text)
    {
        Assert.Empty(_issues);
        var body = await StoredBodyAsync();
        Assert.Contains($"<strong>{text}</strong>", body);
        Assert.DoesNotContain("script", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("alert", body);
    }

    [When(@"^a template body with a link to `([^`]+)` and text ""([^""]+)"" is saved$")]
    public async Task UnsafeLink(string target, string text) =>
        _issues = await templates.SaveAsync(EmailTypes.BookingConfirmation, "en", body: $"<p><a href=\"{target}\">{text}</a></p>");

    [Then(@"^the stored body contains the text ""([^""]+)"" without a link$")]
    public async Task TextWithoutLink(string text)
    {
        Assert.Empty(_issues);
        var body = await StoredBodyAsync();
        Assert.Contains(text, body);
        Assert.DoesNotContain("<a", body);
        Assert.DoesNotContain("javascript", body);
    }

    // --- Placeholders ---

    [Given(@"^a template body ""([^""]+)""$")]
    public Task TemplateBody(string body) => templates.CustomizeAsync(EmailTypes.BookingConfirmation, "en", body: $"<p>{body}</p>");

    [When(@"^the email is sent to ""(\w+) (\w+)""$")]
    public async Task SentToName(string first, string last)
    {
        await driver.CreateUserAsync("anna", [Permissions.BookResources], act: false);
        await driver.SetNameAsync("anna", first, last);
        await BookAsync("anna");
    }

    [Then(@"^the body reads ""([^""]+)""$")]
    public void BodyReads(string text)
    {
        var mail = Confirmation();
        Assert.Contains($"<p>{text}</p>", mail.HtmlBody);
        Assert.StartsWith(text + "\n", mail.TextBody);
    }

    [When(@"^an email is sent to a user with first name ""([^""]+)""$")]
    public async Task SentToFirstName(string first)
    {
        await driver.CreateUserAsync("ann", [Permissions.BookResources], act: false);
        await driver.SetNameAsync("ann", first, "");
        await BookAsync("ann");
    }

    [Then(@"^the body shows ""([^""]+)"" as text$")]
    public void ShowsAsText(string text)
    {
        var mail = Confirmation();
        Assert.Contains(System.Net.WebUtility.HtmlEncode(text), mail.HtmlBody);
        Assert.DoesNotContain(text, mail.HtmlBody);
        Assert.Contains(text, mail.TextBody);
    }

    [When(@"^a user saves the ""([^""]+)"" template without `\{(\w+)\}`$")]
    public async Task SavesWithout(string name, string placeholder)
    {
        var type = EmailTemplateSteps.TypeOf(name);
        var body = (await templates.DefaultAsync(type, "en")).BodyHtml.Replace($"{{{placeholder}}}", "");
        _issues = await templates.SaveAsync(type, "en", body: body);
    }

    [When(@"^a user saves the ""([^""]+)"" template with body ""([^""]+)""$")]
    public async Task SavesWithBody(string name, string body) =>
        _issues = await templates.SaveAsync(EmailTemplateSteps.TypeOf(name), "en", body: $"<p>{body}</p>");

    [When(@"^a user saves the ""([^""]+)"" template with subject ""([^""]+)""$")]
    public async Task SavesWithSubject(string name, string subject) =>
        _issues = await templates.SaveAsync(EmailTemplateSteps.TypeOf(name), "en", subject: subject);

    // --- Branding ---

    [Given(@"^the (English|German) ""([^""]+)"" body starts with `\{Logo\}`$")]
    public Task BodyStartsWithLogo(string language, string name) =>
        templates.CustomizeAsync(EmailTemplateSteps.TypeOf(name), EmailTemplateSteps.CultureOf(language), body: "<p>{Logo}</p><p>Hello {RecipientName}</p>");

    [When(@"^an administrator invites ""([^""]+)""$")]
    public async Task AdministratorInvites(string email)
    {
        var admin = await driver.AdministratorAsync();
        var userName = email.Split('@')[0];
        var result = await driver.WithAsync<Slotter.Users.UserAdminService, Slotter.Users.UserResult>(s => s.CreateAsync(admin,
            new Slotter.Users.UserInput { UserName = userName, Email = email, FirstName = "Anna", LastName = "Example" }, password: null));
        Assert.True(result.Succeeded, string.Join(", ", result.Issues.Select(i => i.Code)));
    }

    [Then(@"^the invitation email shows the configured logo at the start of the body$")]
    public void InvitationStartsWithLogo()
    {
        var mail = Assert.Single(driver.Server.Emails.Sent, m => m.Type == EmailTypes.Invitation);
        var body = mail.HtmlBody[(mail.HtmlBody.IndexOf("<body", StringComparison.Ordinal))..];
        Assert.Matches(@"^<body[^>]*><p><img src=""https://slotter\.example\.org/branding/logo\?v=[0-9a-f]{8}""", body);
    }

    [Then(@"^the confirmation email to ""([^""]+)"" has the subject ""([^""]+)""$")]
    public void ConfirmationSubject(string email, string subject) =>
        Assert.Equal(subject, Assert.Single(driver.Server.Emails.Sent, m => m.To.Address == email && m.Type == EmailTypes.ConfirmEmail).Subject);

    [Then(@"^nothing is saved and the error names `\{(\w+)\}`$")]
    public async Task NothingSaved(string placeholder)
    {
        Assert.Contains(_issues, i => i.Placeholder == placeholder);
        Assert.Equal(0, await StoredCountAsync());
    }

    [Given(@"^the ""([^""]+)"" body contains `\{Details\}`$")]
    public Task BodyWithDetails(string name) =>
        templates.CustomizeAsync(EmailTemplateSteps.TypeOf(name), "en", body: "<p>Your booking:</p><p>{Details}</p><p>Thanks</p>");

    [When(@"^""(\w+)"" books ""([^""]+)""$")]
    public Task BooksResource(string userName, string resource) => BookAsync(userName, resource: resource);

    [Then(@"^the email lists ""([^""]+)"" where `\{Details\}` was$")]
    public void ListsWhereDetails(string text)
    {
        var details = System.Text.RegularExpressions.Regex.Match(Confirmation().HtmlBody, "<p>Your booking:</p><p>(.*?)</p><p>Thanks</p>");
        Assert.True(details.Success, "The body has no paragraph where {Details} was.");
        Assert.Contains(text, details.Groups[1].Value);
        Assert.DoesNotContain("{Details}", Confirmation().HtmlBody);
    }

    [Given(@"^the ""([^""]+)"" subject is ""([^""]+)""$")]
    public Task Subject(string name, string subject) => templates.CustomizeAsync(EmailTemplateSteps.TypeOf(name), "en", subject);

    [When(@"^""admin"" assigns event ""([^""]+)"" to ""(\w+)""$")]
    public async Task AssignsEvent(string name, string responsible)
    {
        var resource = await driver.CreateResourceAsync("Laser cutter");
        await driver.CreateUserAsync(responsible, [Permissions.ManageEvents, Permissions.BookResources], act: false);
        await driver.CreateEventAsync(new EventInput(name, null, Start, End, null, null, driver.User(responsible).Id,
            [new EventResourceInput(resource, EventResourceMode.Use, null)], new EventRegistrationInput(false)));
    }

    [Then(@"^""(\w+)"" receives an email with subject ""([^""]+)""$")]
    public void ReceivesSubject(string userName, string subject) => Assert.Equal(subject, MailTo(userName, EmailTypes.EventAssigned).Subject);

    // --- Action link and plain text ---

    [Given(@"^the action label of ""([^""]+)"" is ""([^""]+)""$")]
    public Task ActionLabel(string name, string label) => templates.CustomizeAsync(EmailTemplateSteps.TypeOf(name), "en", action: label);

    [When(@"^""(\w+)"" books$")]
    public Task Books(string userName) => BookAsync(userName);

    [Then(@"^the email contains a link ""([^""]+)"" to the booking details page$")]
    public void LinkToBooking(string label)
    {
        var mail = Confirmation();
        Assert.Matches($"<a href=\"[^\"]*/bookings/{_booking}\"[^>]*>{System.Text.RegularExpressions.Regex.Escape(label)}</a>", mail.HtmlBody);
        Assert.Matches($"{label}: \\S*/bookings/{_booking}", mail.TextBody);
    }

    [Given(@"^a template body with a link ""([^""]+)"" to `([^`]+)`$")]
    public Task BodyWithLink(string text, string url) =>
        templates.CustomizeAsync(EmailTypes.BookingConfirmation, "en", body: $"<p>Read the <a href=\"{url}\">{text}</a>.</p>");

    [When(@"^the email is sent$")]
    public Task EmailSent() => BookAsync("jdoe");

    [Then(@"^the plain-text part contains ""([^""]+)""$")]
    public void PlainTextContains(string text) => Assert.Contains(text, Confirmation().TextBody);

    // --- Reset ---

    [When(@"^a user resets it$")]
    public async Task ResetsIt()
    {
        var admin = await driver.AdministratorAsync();
        var (type, culture) = Assert.Single(templates.Saved.Keys);
        Assert.True(await driver.WithAsync<EmailTemplateService, bool>(s => s.ResetAsync(admin, type, culture)));
    }

    [Then(@"^the next reminder uses the default English text$")]
    public async Task ReminderDefault()
    {
        await BookAsync("jdoe");
        driver.Server.SetLocal(driver.Day(0, 13));
        await driver.Server.Services.GetServices<IHostedService>().OfType<BookingReminderService>().Single().SendDueAsync();
        var mail = MailTo("jdoe", EmailTypes.BookingReminder);
        var defaults = await templates.DefaultAsync(EmailTypes.BookingReminder, "en");
        Assert.Equal(defaults.Subject.Replace("{Interval}", Interval(Start, End, "en")), mail.Subject);
        Assert.Contains($">{defaults.ActionLabel}</a>", mail.HtmlBody);
    }

    // --- Events ---

    [When(@"^""admin"" saves the (English|German) ""([^""]+)"" template$")]
    public Task AdminSaves(string language, string name) =>
        templates.CustomizeAsync(EmailTemplateSteps.TypeOf(name), EmailTemplateSteps.CultureOf(language), subject: "Welcome to {ProductName}");

    [Then(@"^the event log contains ""Email template changed"" with ""([^""]+)"" and ""(English|German)""$")]
    public async Task EventRecorded(string name, string language)
    {
        var entries = await service.EventLogAsync();
        Assert.Contains(entries, e => e.Contains($"changed email template {name} ({language})."));
    }
}
