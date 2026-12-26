using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Slotter.Configuration;
using Slotter.EventLog;

namespace Slotter.Email;

public interface IEmailService
{
    /// <summary>
    /// Sends one message immediately. Returns true if the server accepted it.
    /// Delivery errors are logged and recorded as <c>Email.DeliveryFailed</c>; only cancellation throws.
    /// Returns false without sending when email is disabled.
    /// </summary>
    Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default);
}

public sealed class SmtpEmailService(
    IOptionsMonitor<EmailOptions> options,
    IEventRecorder events,
    ILogger<SmtpEmailService> logger,
    IOptions<AppOptions>? app = null) : IEmailService
{
    public async Task<bool> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var o = options.CurrentValue;
        if (!o.Enabled)
        {
            logger.LogInformation("Email disabled; {Type} email not sent.", message.Type);
            return false;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(o.TimeoutSeconds));
        try
        {
            using var client = new SmtpClient { Timeout = o.TimeoutSeconds * 1000 };
            await client.ConnectAsync(o.Host, o.Port, ToSocketOptions(o.Security), timeout.Token);
            if (!string.IsNullOrEmpty(o.UserName))
            {
                await client.AuthenticateAsync(o.UserName, o.Password, timeout.Token);
            }

            await client.SendAsync(new SendRequest(ToMime(message, o, app?.Value.Name ?? new AppOptions().Name)), timeout.Token);
            await client.DisconnectAsync(quit: true, timeout.Token);
            logger.LogDebug("Sent {Type} email to {Recipient}.", message.Type, message.To.Address);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var reason = ex is OperationCanceledException ? $"Timeout after {o.TimeoutSeconds} s" : $"{ex.GetType().Name}: {ex.Message}";
            logger.LogError(ex, "Sending {Type} email to {Recipient} failed.", message.Type, message.To.Address);
            await events.RecordAsync(new EventRecord(EventLevel.Error, EventCategory.Email, EventTypes.Email.DeliveryFailed,
                Subject: Subject(message.To),
                Details: new Dictionary<string, string>
                {
                    [EventDetailKeys.EmailType] = message.Type,
                    [EventDetailKeys.Reason] = reason,
                }), ct);
            return false;
        }
    }

    public static SecureSocketOptions ToSocketOptions(SmtpSecurity security) => security switch
    {
        SmtpSecurity.None => SecureSocketOptions.None,
        SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
        SmtpSecurity.Ssl => SecureSocketOptions.SslOnConnect,
        _ => throw new ArgumentOutOfRangeException(nameof(security), security, null),
    };

    private static EventSubject Subject(EmailRecipient to) =>
        to.User is { } user ? EventSubject.User(user) : new EventSubject(SubjectTypes.EmailAddress, to.Address, to.Address);

    private static MimeMessage ToMime(EmailMessage message, EmailOptions o, string instanceName)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(o.FromName.Length > 0 ? o.FromName : instanceName, o.FromAddress));
        mime.To.Add(new MailboxAddress(message.To.DisplayName ?? "", message.To.Address));
        mime.Subject = message.Subject;
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();
        return mime;
    }
}
