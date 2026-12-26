using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;
using Slotter.AcceptanceTests.Support;
using Slotter.Email;
using Slotter.EventLog;
using Slotter.Tests.Email;
using Slotter.Tests.Web;

namespace Slotter.AcceptanceTests.Steps.Service;

/// <summary>
/// Email delivery through the app's SMTP service (<see cref="SmtpEmailService"/>) against an in-process SMTP server
/// (<see cref="SmtpTestServer"/>) or a plain socket. "a feature sends an email" sends a test message through <see cref="IEmailService"/>.
/// </summary>
[Binding]
[Scope(Feature = "email-delivery")]
public sealed class EmailDeliverySteps(SlotterDriver driver, ServiceSteps service) : IAsyncDisposable
{
    private readonly Dictionary<string, string> _settings = new() { ["Email:Security"] = "None", ["Email:Host"] = "127.0.0.1" };
    private SmtpTestServer? _smtp;
    private TcpListener? _socket;
    private bool? _sent;
    private TimeSpan _took;
    private Exception? _startup;
    private Task<byte[]>? _firstBytes;

    public async ValueTask DisposeAsync()
    {
        _socket?.Stop();
        if (_smtp is not null)
        {
            await _smtp.DisposeAsync();
        }
    }

    private void Start()
    {
        driver.UseSmtp = true;
        if (_smtp is null && _socket is null && !_settings.ContainsKey("Email:Port"))
        {
            _smtp = new SmtpTestServer();
            _settings["Email:Port"] = _smtp.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        foreach (var (key, value) in _settings)
        {
            driver.Configure(key, value);
        }
    }

    /// <summary>A socket that accepts one connection and records the first bytes the client sends.</summary>
    private void Socket()
    {
        _socket = new TcpListener(IPAddress.Loopback, 0);
        _socket.Start();
        _settings["Email:Port"] = ((IPEndPoint)_socket.LocalEndpoint).Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _firstBytes = Task.Run(async () =>
        {
            using var client = await _socket.AcceptTcpClientAsync();
            var buffer = new byte[16];
            var read = await client.GetStream().ReadAsync(buffer);
            return buffer[..read];
        });
    }

    private async Task SendAsync(string to = "anna@example.com")
    {
        if (!driver.HasServerStarted)
        {
            Start();
        }

        _ = driver.Server;
        var message = new EmailMessage(new EmailRecipient(to), EmailTypes.BookingConfirmation, "Test", "<p>Hello</p>", "Hello");
        var watch = Stopwatch.StartNew();
        _sent = await driver.WithAsync<IEmailService, bool>(s => s.SendAsync(message));
        _took = watch.Elapsed;
    }

    private async Task<List<Slotter.EventLog.EventLogEntry>> FailuresAsync() =>
        [.. (await service.EventEntriesAsync()).Where(e => e.Type == EventTypes.Email.DeliveryFailed)];

    // --- Connection ---

    [Given(@"^`Email:UserName` is empty$")]
    public void NoUserName() => _settings["Email:UserName"] = "";

    [When(@"^an email is sent$")]
    public Task EmailSent() => SendAsync();

    /// <summary><c>appsettings.json</c> leaves it empty, so the instance name is used.</summary>
    [Given(@"^`Email:FromName` is not set$")]
    public void FromNameNotSet()
    {
    }

    [Then(@"^the sender name is ""([^""]+)""$")]
    public void SenderName(string name) => Assert.Equal(name, Assert.Single(_smtp!.Messages).From.Mailboxes.Single().Name);

    [Then(@"^the system does not authenticate$")]
    public void NotAuthenticated()
    {
        // The test server offers no AUTH; an attempt to authenticate would fail the delivery.
        Assert.True(_sent);
        Assert.Single(_smtp!.Messages);
    }

    [Given(@"^`Email:Security` is `Ssl` and `Email:Port` is 465$")]
    public void ImplicitTls()
    {
        _settings["Email:Security"] = "Ssl";
        _settings["Email:TimeoutSeconds"] = "2";
        Socket();
    }

    [Then(@"^the connection is encrypted from the first byte$")]
    public async Task EncryptedFromStart()
    {
        var bytes = await _firstBytes!.WaitAsync(TimeSpan.FromSeconds(10));
        // A TLS handshake record (0x16, version 3.x) instead of waiting for the SMTP greeting.
        Assert.True(bytes.Length >= 2, "The client sent nothing.");
        Assert.Equal((0x16, 0x03), (bytes[0], bytes[1]));
        Assert.False(_sent);
    }

    [Given(@"^`Email:Security` is `StartTls` and the server does not offer STARTTLS$")]
    public void StartTlsNotOffered() => _settings["Email:Security"] = "StartTls";

    [Then(@"^nothing is sent and the delivery counts as failed$")]
    public async Task NothingSent()
    {
        Assert.False(_sent);
        Assert.Empty(_smtp!.Messages);
        Assert.Single(await FailuresAsync());
    }

    // --- Configuration ---

    [Given(@"^`Email:Enabled` is true and `Email:Host` is empty$")]
    public void MissingHost()
    {
        _settings["Email:Enabled"] = "true";
        _settings["Email:Host"] = "";
        _settings["Email:FromAddress"] = "slotter@example.org";
    }

    [Given(@"^`Email:Security` is `3`$")]
    public void UndefinedSecurity()
    {
        _settings["Email:Enabled"] = "true";
        _settings["Email:FromAddress"] = "slotter@example.org";
        _settings["Email:Security"] = "3";
    }

    [When(@"^the application starts$")]
    public void Starts()
    {
        using var app = new SlotterWebFactory(_settings);
        _startup = Record.Exception(() => app.Services);
    }

    [Then(@"^startup fails with a message naming `([\w:]+)`$")]
    public void StartupFails(string key)
    {
        Assert.NotNull(_startup);
        Assert.Contains(key, _startup.ToString());
    }

    // --- Sending ---

    [When(@"^a feature sends an email to ""([^""]+)"" and the server accepts it$")]
    public Task SendsTo(string address) => SendAsync(address);

    [Then(@"^the feature learns that it was sent and the server received one message from the configured sender with both HTML and plain-text parts$")]
    public void Received()
    {
        Assert.True(_sent);
        var message = Assert.Single(_smtp!.Messages);
        Assert.Equal("slotter@example.org", message.From.Mailboxes.Single().Address);
        Assert.Equal("anna@example.com", message.To.Mailboxes.Single().Address);
        Assert.Equal(("<p>Hello</p>", "Hello"), (message.HtmlBody, message.TextBody.Trim()));
    }

    [Given(@"^the SMTP server is not reachable$")]
    public void Unreachable()
    {
        _settings["Email:Port"] = SmtpTestServer.FreePort().ToString(System.Globalization.CultureInfo.InvariantCulture);
        _settings["Email:TimeoutSeconds"] = "2";
    }

    [When(@"^a feature sends an email$")]
    public Task FeatureSends() => SendAsync();

    [Then(@"^the feature learns after at most `TimeoutSeconds` that the email was not sent, and continues$")]
    public void NotSentInTime()
    {
        Assert.False(_sent);
        Assert.True(_took < TimeSpan.FromSeconds(2 + 1), $"Sending took {_took}.");
    }

    [Given(@"^the SMTP server rejects the login$")]
    public void RejectsLogin()
    {
        // The test server offers no AUTH, so the login fails.
        _settings["Email:UserName"] = "slotter";
        _settings["Email:Password"] = "wrong";
    }

    [When(@"^""([^""]+)"" registers$")]
    public async Task Registers(string email)
    {
        Start();
        // The first account becomes administrator; this one is not meant to.
        await driver.AdministratorAsync();
        using var client = driver.HttpClient();
        var response = await client.PostFormAsync("/account/register", "register",
            new() { ["Input.Email"] = email, ["Input.Password"] = "Secret-123", ["Input.ConfirmPassword"] = "Secret-123" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        // The confirmation email is sent after the response.
        await driver.Server.QueuedEmailsSentAsync();
    }

    [Then(@"^the account is created$")]
    public async Task AccountCreated()
    {
        await using var db = await driver.DbAsync();
        Assert.True(await db.Users.AnyAsync(u => u.Email == "anna@example.com"));
    }

    [Then(@"^an Error event ""Email to ([^""]+) could not be sent"" with email type ""(\w+)"" and the reason is stored$")]
    public async Task ErrorStored(string address, string type)
    {
        var entry = Assert.Single(await FailuresAsync());
        Assert.Equal(EventLevel.Error, entry.Level);
        Assert.Equal(address, entry.SubjectName);
        Assert.Equal(type, entry.Details[EventDetailKeys.EmailType]);
        Assert.False(string.IsNullOrWhiteSpace(entry.Details[EventDetailKeys.Reason]));
        Assert.Contains(await service.EventLogAsync(), e => e.Contains(address));
    }

    [Given(@"^`Email:Enabled` is false$")]
    public void Disabled()
    {
        _settings["Email:Enabled"] = "false";
        Socket();
    }

    [Then(@"^no connection is opened, the feature learns that the email was not sent and no event is recorded$")]
    public async Task NoConnection()
    {
        Assert.False(_sent);
        Assert.False(_firstBytes!.IsCompleted || _socket!.Pending(), "A connection was opened.");
        Assert.Empty(await FailuresAsync());
    }
}
