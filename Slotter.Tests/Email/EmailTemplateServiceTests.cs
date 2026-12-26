using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Tests.Bookings;

namespace Slotter.Tests.Email;

public sealed class EmailTemplateServiceTests : BookingTestBase
{
    private readonly EmailTemplateService _service;

    public EmailTemplateServiceTests() => _service = Scope.ServiceProvider.GetRequiredService<EmailTemplateService>();

    private static EmailTemplateInput Input(string subject = "Subject", string body = "<p>Hello {RecipientName}</p>", string action = "Open") =>
        new(subject, body, action);

    private EmailMessage Render(string type, string culture, IReadOnlyDictionary<string, string>? values = null)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            return Scope.ServiceProvider.GetRequiredService<EmailTemplateRenderer>()
                .Render(new EmailRecipient("jdoe@example.org"), type, values ?? new Dictionary<string, string>(), "https://slotter.test/bookings/1");
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public async Task Customized_template_is_used_and_other_language_keeps_the_default()
    {
        await InitAsync();

        Assert.Empty(await _service.SaveAsync(Admin, EmailTypes.BookingConfirmation, "de",
            Input("Ihre Buchung {Interval}", "<p>Hallo <b>{RecipientName}</b></p><p>Siehe <a href=\"https://example.org/rules\">Hausordnung</a></p>", "Meine Buchung öffnen")));

        var values = new Dictionary<string, string> { ["Interval"] = "Mo. 13:00", ["RecipientName"] = "<i>Ann</i>" };
        var german = Render(EmailTypes.BookingConfirmation, "de", values);
        Assert.Equal("Ihre Buchung Mo. 13:00", german.Subject);
        Assert.Contains("<p>Hallo <b>&lt;i&gt;Ann&lt;/i&gt;</b></p>", german.HtmlBody);
        Assert.Contains(">Meine Buchung &#246;ffnen</a>", german.HtmlBody);
        Assert.Equal("Hallo <i>Ann</i>\n\nSiehe Hausordnung (https://example.org/rules)\n\nMeine Buchung öffnen: https://slotter.test/bookings/1\n", german.TextBody);

        var english = Render(EmailTypes.BookingConfirmation, "en", values);
        Assert.Equal("Booking confirmed: Mo. 13:00", english.Subject);
        Assert.Equal(new HashSet<(string, string)> { (EmailTypes.BookingConfirmation, "de") }, await _service.GetCustomizedAsync());
    }

    [Fact]
    public async Task Save_sanitizes_the_body()
    {
        await InitAsync();

        Assert.Empty(await _service.SaveAsync(Admin, EmailTypes.Invitation, "en",
            Input(body: "<p><script>alert(1)</script><b>Welcome</b> <a href=\"javascript:alert(1)\">Click</a></p>")));

        var stored = await _service.GetAsync(EmailTypes.Invitation, "en");
        Assert.Equal(("<p><b>Welcome</b> Click</p>", true), (stored.BodyHtml, stored.Customized));
    }

    [Fact]
    public void Logo_is_allowed_only_in_the_body()
    {
        var (_, issues) = EmailTemplateService.Validate(EmailTypes.BookingReminder, new EmailTemplateInput("{Logo} Reminder", "<p>{Logo}</p>", "Open"));

        Assert.Equal([new EmailTemplateIssue(EmailTemplateIssueCode.BodyOnlyPlaceholder, EmailTemplateFields.Subject, "Logo")], issues);
    }

    [Fact]
    public void Examples_leave_out_branding_placeholders() =>
        Assert.DoesNotContain(EmailPlaceholders.ProductName, EmailPlaceholders.For(EmailTypes.Invitation).Where(p => !EmailPlaceholders.IsBranding(p.Name)).Select(p => p.Name));

    [Fact]
    public async Task Unknown_and_missing_required_placeholders_prevent_saving()
    {
        await InitAsync();

        var unknown = await _service.SaveAsync(Admin, EmailTypes.BookingReminder, "en", Input(subject: "{Title}", body: "<p>Hi {Code}</p>"));
        Assert.Equal(
            [new(EmailTemplateIssueCode.UnknownPlaceholder, EmailTemplateFields.Subject, "Title"), new(EmailTemplateIssueCode.UnknownPlaceholder, EmailTemplateFields.Body, "Code")],
            unknown);

        var missing = await _service.SaveAsync(Admin, EmailTypes.PasswordResetCode, "en", Input());
        Assert.Equal([new EmailTemplateIssue(EmailTemplateIssueCode.MissingPlaceholder, EmailTemplateFields.Body, "Code")], missing);
        Assert.Empty(await _service.GetCustomizedAsync());
    }

    [Fact]
    public async Task Empty_and_too_long_fields_are_errors()
    {
        await InitAsync();

        var issues = await _service.SaveAsync(Admin, EmailTypes.Invitation, "en",
            Input(subject: " ", body: "<p><img src=\"x.png\"></p>", action: new string('a', EmailTemplate.ActionLabelMaxLength + 1)));

        Assert.Equal(
            [new(EmailTemplateIssueCode.Required, EmailTemplateFields.Subject), new(EmailTemplateIssueCode.TooLong, EmailTemplateFields.ActionLabel), new(EmailTemplateIssueCode.Required, EmailTemplateFields.Body)],
            issues);
    }

    [Fact]
    public async Task Text_in_braces_that_is_no_placeholder_name_is_kept()
    {
        await InitAsync();

        Assert.Empty(await _service.SaveAsync(Admin, EmailTypes.Invitation, "en", Input(body: "<p>{ not a placeholder }</p>")));
    }

    [Fact]
    public async Task Without_permission_nothing_is_saved_or_reset()
    {
        await InitAsync();
        Assert.Empty(await _service.SaveAsync(Admin, EmailTypes.Invitation, "en", Input()));

        Assert.Equal([new EmailTemplateIssue(EmailTemplateIssueCode.NotAllowed, EmailTemplateFields.General)],
            await _service.SaveAsync(P(Jdoe), EmailTypes.Invitation, "en", Input()));
        Assert.False(await _service.ResetAsync(P(Jdoe), EmailTypes.Invitation, "en"));
        Assert.Single(await _service.GetCustomizedAsync());
    }

    [Fact]
    public async Task Unknown_type_or_language_is_rejected()
    {
        await InitAsync();

        Assert.Equal(EmailTemplateIssueCode.UnknownType, Assert.Single(await _service.SaveAsync(Admin, "Nope", "en", Input())).Code);
        Assert.Equal(EmailTemplateIssueCode.UnknownType, Assert.Single(await _service.SaveAsync(Admin, EmailTypes.Invitation, "fr", Input())).Code);
    }

    [Fact]
    public async Task Reset_restores_the_default_and_both_changes_are_recorded()
    {
        await InitAsync();
        Assert.Empty(await _service.SaveAsync(Admin, EmailTypes.BookingReminder, "en", Input(subject: "See you soon")));
        Assert.Equal("See you soon", Render(EmailTypes.BookingReminder, "en").Subject);

        Assert.True(await _service.ResetAsync(Admin, EmailTypes.BookingReminder, "en"));
        Assert.True(await _service.ResetAsync(Admin, EmailTypes.BookingReminder, "en"));

        Assert.Equal("Reminder: booking {Interval}", Render(EmailTypes.BookingReminder, "en").Subject);
        Assert.False((await _service.GetAsync(EmailTypes.BookingReminder, "en")).Customized);
        await using var db = await Scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        var events = await db.EventLogEntries.AsNoTracking().Where(e => e.SubjectType == SubjectTypes.EmailTemplate).OrderBy(e => e.Id).ToListAsync();
        Assert.Equal([EventTypes.System.EmailTemplateChanged, EventTypes.System.EmailTemplateReset], events.Select(e => e.Type));
        Assert.All(events, e => Assert.Equal(("Booking reminder", "en", "admin"), (e.SubjectName, e.Details[EventDetailKeys.Language], e.ActorName)));
    }

    [Theory]
    [InlineData("de-DE", "de")]
    [InlineData("de", "de")]
    [InlineData("fr", "en")]
    [InlineData("", "en")]
    public void Culture_key_falls_back_to_the_language_and_the_default(string culture, string expected) =>
        Assert.Equal(expected, EmailTemplateService.CultureKey(CultureInfo.GetCultureInfo(culture)));
}
