using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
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
        return (new AccountEmailSender(fake, Renderer(), new TestNavigationManager()), fake.Sent);
    }

    private static ApplicationUser Ben => new() { UserName = "ben", FirstName = "Ben", LastName = "Meier", Email = "ben@example.com" };

    [Fact]
    public void English_confirmation_has_subject_text_and_link()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var m = Renderer().Render(new EmailRecipient("ben@example.com"), EmailTypes.ConfirmEmail,
            new Dictionary<string, string> { ["Name"] = "Ben" }, "https://slotter.test/account/confirm-email?userId=1&code=a");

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
            new Dictionary<string, string> { ["Name"] = "Ben" }, "https://slotter.test/x");

        Assert.Equal("E-Mail-Adresse für Slotter bestätigen", m.Subject);
        Assert.Contains("Hallo Ben,", m.TextBody);
    }

    [Fact]
    public void Values_are_encoded_in_html_only()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var m = Renderer().Render(new EmailRecipient("a@example.com"), EmailTypes.ConfirmEmail,
            new Dictionary<string, string> { ["Name"] = "<b>Ann</b>" }, "https://slotter.test/x");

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
    public async Task Invitation_without_link_points_to_sign_in()
    {
        CultureInfo.CurrentUICulture = new CultureInfo("en");
        var (sender, sent) = Sender();

        await sender.SendInvitationAsync(Ben, "ben@example.com", setPasswordLink: null);

        var m = Assert.Single(sent);
        Assert.Equal(EmailTypes.InvitationWithPassword, m.Type);
        Assert.Contains("Sign in: https://slotter.test/account/login", m.TextBody);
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

    private sealed class TestNavigationManager : NavigationManager
    {
        public TestNavigationManager() => Initialize("https://slotter.test/", "https://slotter.test/");
    }
}
