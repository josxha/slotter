using MailKit.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Email;

public sealed class SmtpEmailServiceTests : IDisposable
{
    private readonly AccessControlFixture _f = new();

    public void Dispose() => _f.Dispose();

    private static EmailOptions Options(int port, bool enabled = true) => new()
    {
        Enabled = enabled,
        Host = "127.0.0.1",
        Port = port,
        Security = SmtpSecurity.None,
        FromAddress = "slotter@example.com",
        FromName = "Slotter Test",
        TimeoutSeconds = 5,
    };

    private SmtpEmailService Service(EmailOptions options, IServiceScope scope) =>
        new(new StaticOptionsMonitor(options), scope.ServiceProvider.GetRequiredService<IEventRecorder>(),
            NullLogger<SmtpEmailService>.Instance);

    private static EmailMessage Message(string to = "anna@example.com") =>
        new(new EmailRecipient(to, "Anna"), EmailTypes.ConfirmEmail, "Subject", "<p>Html</p>", "Text");

    [Fact]
    public async Task Accepted_message_has_sender_recipient_and_both_parts()
    {
        await using var server = new SmtpTestServer();
        using var scope = _f.Services.CreateScope();

        Assert.True(await Service(Options(server.Port), scope).SendAsync(Message()));

        var mail = Assert.Single(server.Messages);
        Assert.Equal("slotter@example.com", mail.From.Mailboxes.Single().Address);
        Assert.Equal("Slotter Test", mail.From.Mailboxes.Single().Name);
        Assert.Equal("anna@example.com", mail.To.Mailboxes.Single().Address);
        Assert.Equal("Subject", mail.Subject);
        Assert.Contains("<p>Html</p>", mail.HtmlBody);
        Assert.Contains("Text", mail.TextBody);
        Assert.Empty(await _f.EventsAsync());
    }

    [Fact]
    public async Task Sender_name_defaults_to_the_instance_name()
    {
        await using var server = new SmtpTestServer();
        using var scope = _f.Services.CreateScope();
        var options = Options(server.Port);
        options.FromName = "";
        var service = new SmtpEmailService(new StaticOptionsMonitor(options),
            scope.ServiceProvider.GetRequiredService<IEventRecorder>(), NullLogger<SmtpEmailService>.Instance,
            Microsoft.Extensions.Options.Options.Create(new Slotter.Configuration.AppOptions { Name = "Lab booking" }));

        Assert.True(await service.SendAsync(Message()));

        Assert.Equal("Lab booking", Assert.Single(server.Messages).From.Mailboxes.Single().Name);
    }

    [Fact]
    public async Task Rejected_recipient_returns_false_and_records_event()
    {
        await using var server = new SmtpTestServer(rejectRecipients: true);
        var user = await _f.CreateUserAsync("anna", email: "anna@example.com");
        using var scope = _f.Services.CreateScope();

        var message = Message() with { To = EmailRecipient.For(user, "anna@example.com") };
        Assert.False(await Service(Options(server.Port), scope).SendAsync(message));

        var e = (await _f.EventsAsync()).Single(x => x.Type == EventTypes.Email.DeliveryFailed);
        Assert.Equal((EventLevel.Error, EventCategory.Email, SubjectTypes.User, user.Id, EmailTypes.ConfirmEmail),
            (e.Level, e.Category, e.SubjectType, e.SubjectId, e.Details[EventDetailKeys.EmailType]));
        Assert.StartsWith("SmtpCommandException", e.Details[EventDetailKeys.Reason]);
        Assert.Null(e.ActorUserId);
    }

    [Fact]
    public async Task Unreachable_server_returns_false_and_names_the_address()
    {
        using var scope = _f.Services.CreateScope();

        Assert.False(await Service(Options(SmtpTestServer.FreePort()), scope).SendAsync(Message("nobody@example.com")));

        var e = (await _f.EventsAsync()).Single();
        Assert.Equal((SubjectTypes.EmailAddress, "nobody@example.com"), (e.SubjectType, e.SubjectName));
    }

    [Fact]
    public async Task StartTls_not_offered_fails_without_sending()
    {
        await using var server = new SmtpTestServer();
        using var scope = _f.Services.CreateScope();
        var options = Options(server.Port);
        options.Security = SmtpSecurity.StartTls;

        Assert.False(await Service(options, scope).SendAsync(Message()));

        Assert.Empty(server.Messages);
        Assert.Contains(await _f.EventsAsync(), e => e.Type == EventTypes.Email.DeliveryFailed);
    }

    [Fact]
    public async Task Disabled_sends_nothing_and_records_no_event()
    {
        await using var server = new SmtpTestServer();
        using var scope = _f.Services.CreateScope();

        Assert.False(await Service(Options(server.Port, enabled: false), scope).SendAsync(Message()));

        Assert.Empty(server.Messages);
        Assert.Empty(await _f.EventsAsync());
    }

    [Fact]
    public async Task Cancellation_by_caller_throws()
    {
        await using var server = new SmtpTestServer();
        using var scope = _f.Services.CreateScope();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(Options(server.Port), scope).SendAsync(Message(), cts.Token));
    }

    [Theory]
    [InlineData(SmtpSecurity.None, SecureSocketOptions.None)]
    [InlineData(SmtpSecurity.StartTls, SecureSocketOptions.StartTls)]
    [InlineData(SmtpSecurity.Ssl, SecureSocketOptions.SslOnConnect)]
    public void Security_maps_to_socket_options(SmtpSecurity security, SecureSocketOptions expected) =>
        Assert.Equal(expected, SmtpEmailService.ToSocketOptions(security));

    private sealed class StaticOptionsMonitor(EmailOptions value) : IOptionsMonitor<EmailOptions>
    {
        public EmailOptions CurrentValue => value;
        public EmailOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<EmailOptions, string?> listener) => null;
    }
}
