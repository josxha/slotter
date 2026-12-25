using System.Globalization;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Email;
using Slotter.Resources;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Email;

public sealed class AccountEmailTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly CultureInfo _culture = CultureInfo.CurrentUICulture;

    public void Dispose()
    {
        CultureInfo.CurrentUICulture = _culture;
        _f.Dispose();
    }

    private EmailTemplateRenderer Renderer() =>
        new(_f.Services.GetRequiredService<IStringLocalizer<AppStrings>>());

    private (AccountEmailSender Sender, List<EmailMessage> Sent) Sender()
    {
        var fake = new FakeEmailService();
        return (new AccountEmailSender(fake, Renderer(), new StaticOptionsMonitor<AppOptions>(new AppOptions { PublicUrl = "https://slotter.test" }), new StaticOptionsMonitor<EmailOptions>(new EmailOptions { Enabled = true })), fake.Sent);
    }

    private static ApplicationUser Ben => new() { UserName = "ben", FirstName = "Ben", LastName = "Meier", Email = "ben@example.com" };

    [Fact]
    public void English_confirmation_has_subject_text_and_link()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var m = Renderer().Render(new EmailRecipient("ben@example.com"), EmailTypes.ConfirmEmail,
            new Dictionary<string, string> { ["RecipientName"] = "Ben" }, "https://slotter.test/account/confirm-email?userId=1&code=a");

        Assert.Equal("Confirm your email address for Slotter", m.Subject);
        Assert.Contains("Hello Ben,", m.TextBody);
        Assert.Contains("Confirm email address: https://slotter.test/account/confirm-email?userId=1&code=a", m.TextBody);
        Assert.Contains("href=\"https://slotter.test/account/confirm-email?userId=1&amp;code=a\"", m.HtmlBody);
    }

    [Fact]
    public void German_culture_renders_german_text()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("de");
        var m = Renderer().Render(new EmailRecipient("ben@example.com"), EmailTypes.ConfirmEmail,
            new Dictionary<string, string> { ["RecipientName"] = "Ben" }, "https://slotter.test/x");

        Assert.Equal("E-Mail-Adresse für Slotter bestätigen", m.Subject);
        Assert.Contains("Hallo Ben,", m.TextBody);
    }

    [Fact]
    public async Task Sender_uses_the_preferred_culture_of_the_recipient_then_the_request()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var (sender, sent) = Sender();
        var ben = Ben;
        ben.PreferredCulture = "de";

        await sender.SendPasswordResetLinkAsync(ben, ben.Email!, "https://slotter.test/account/reset-password?code=a");
        await sender.SendInvitationAsync(Ben, "ben@example.com", "https://slotter.test/account/set-password");

        Assert.Equal(["Passwort für Slotter zurücksetzen", "Your Slotter account"], sent.Select(m => m.Subject));
        Assert.Equal("en", CultureInfo.CurrentUICulture.Name);
    }

    [Fact]
    public void Values_are_encoded_in_html_only()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var m = Renderer().Render(new EmailRecipient("a@example.com"), EmailTypes.ConfirmEmail,
            new Dictionary<string, string> { ["RecipientName"] = "<b>Ann</b>" }, "https://slotter.test/x");

        Assert.Contains("Hello &lt;b&gt;Ann&lt;/b&gt;,", m.HtmlBody);
        Assert.DoesNotContain("<b>Ann</b>", m.HtmlBody);
        Assert.Contains("Hello <b>Ann</b>,", m.TextBody);
    }

    [Fact]
    public async Task Invitation_with_link_asks_to_set_password()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var (sender, sent) = Sender();

        Assert.True(await sender.SendInvitationAsync(Ben, "ben@example.com", "https://slotter.test/account/reset-password?code=x"));

        var m = Assert.Single(sent);
        Assert.Equal((EmailTypes.Invitation, "ben@example.com", "Ben Meier"), (m.Type, m.To.Address, m.To.DisplayName));
        Assert.Contains("user name ben", m.TextBody);
        Assert.Contains("Set password: https://slotter.test/account/reset-password?code=x", m.TextBody);
    }

    [Fact]
    public async Task Password_reset_link_is_sent_to_the_given_address()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var (sender, sent) = Sender();

        await sender.SendPasswordResetLinkAsync(Ben, "ben@example.com", "https://slotter.test/account/reset-password?code=y");

        var m = Assert.Single(sent);
        Assert.Equal((EmailTypes.PasswordReset, "Reset your Slotter password"), (m.Type, m.Subject));
        Assert.Equal("ben", m.To.User?.UserName);
    }

    [Fact]
    public async Task Links_use_the_configured_base_url_not_the_request_host()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var (sender, sent) = Sender();

        await sender.SendPasswordResetLinkAsync(Ben, "ben@example.com", "https://attacker.example/account/reset-password?code=y");

        Assert.Contains("Reset password: https://slotter.test/account/reset-password?code=y", Assert.Single(sent).TextBody);
        Assert.DoesNotContain("attacker.example", sent[0].HtmlBody);
    }

    [Theory]
    [InlineData("https://slotter.test/app", "account/login", "https://slotter.test/app/account/login")]
    [InlineData("https://slotter.test/app/", "http://internal:8080/account/confirm-email?a=1&b=2", "https://slotter.test/app/account/confirm-email?a=1&b=2")]
    public void Rebase_keeps_path_and_query_only(string baseUrl, string link, string expected)
    {
        var sender = new AccountEmailSender(new FakeEmailService(), Renderer(), new StaticOptionsMonitor<AppOptions>(new AppOptions { PublicUrl = baseUrl }), new StaticOptionsMonitor<EmailOptions>(new EmailOptions { Enabled = true }));
        Assert.Equal(expected, sender.Rebase(link));
    }

    [Fact]
    public async Task Email_disabled_renders_nothing_even_without_a_valid_public_url()
    {
        var fake = new FakeEmailService();
        var sender = new AccountEmailSender(fake, Renderer(), new StaticOptionsMonitor<AppOptions>(new AppOptions { PublicUrl = "not a url" }),
            new StaticOptionsMonitor<EmailOptions>(new EmailOptions { Enabled = false }));

        Assert.False(await sender.SendInvitationAsync(new ApplicationUser { UserName = "jdoe" }, "jdoe@example.org", "https://slotter.test/account/reset-password?code=x"));
        Assert.Empty(fake.Sent);
    }

    [Theory]
    [InlineData("//evil.example/x")]
    [InlineData("https://evil.example/account/login")]
    public void Rebased_link_never_leaves_the_base_host(string link)
    {
        var sender = new AccountEmailSender(new FakeEmailService(), Renderer(), new StaticOptionsMonitor<AppOptions>(new AppOptions { PublicUrl = "https://slotter.test/" }), new StaticOptionsMonitor<EmailOptions>(new EmailOptions { Enabled = true }));
        Assert.Equal("slotter.test", new Uri(sender.Rebase(link)).Host);
    }

    [Fact]
    public void Every_email_type_has_templates()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var l = _f.Services.GetRequiredService<IStringLocalizer<AppStrings>>();
        var types = typeof(EmailTypes).GetFields().Select(f => (string)f.GetValue(null)!);
        Assert.All(types, t => Assert.All(new[] { "Subject", "Body", "Action" },
            part => Assert.False(l[$"Email_{t}_{part}"].ResourceNotFound, $"Email_{t}_{part}")));
    }

    private sealed class FakeEmailService : IEmailService
    {
        public List<EmailMessage> Sent { get; } = [];

        public Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
        {
            Sent.Add(message);
            return Task.FromResult(true);
        }
    }

    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
