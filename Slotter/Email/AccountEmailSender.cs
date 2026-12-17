using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Slotter.Configuration;
using Slotter.Data;

namespace Slotter.Email;

public interface IAccountEmailSender
{
    /// <summary>
    /// Tells a user that an administrator created an account. With <paramref name="setPasswordLink"/> the user sets a
    /// password through that link; without it (the administrator set a password) the email links to the sign-in page.
    /// Never contains a password. Returns false if the email was not sent.
    /// </summary>
    Task<bool> SendInvitationAsync(ApplicationUser user, string email, string? setPasswordLink, CancellationToken ct = default);

    /// <summary>
    /// Tells the owner of <paramref name="email"/> that someone tried to register an account with it. Links to the sign-in page.
    /// Returns false if the email was not sent.
    /// </summary>
    Task<bool> SendRegistrationAttemptAsync(ApplicationUser owner, string email, CancellationToken ct = default);
}

/// <summary>
/// Account emails: Identity callbacks (confirmation, password reset) and invitations. Links are passed unencoded.
/// Every link is rebased on <see cref="AppOptions.PublicUrl"/>: only path and query of the given link are kept,
/// so a forged Host header cannot redirect a token to another host. Renders nothing while email is disabled.
/// </summary>
public sealed class AccountEmailSender(
    IEmailService email,
    EmailTemplateRenderer renderer,
    IOptionsMonitor<AppOptions> app,
    IOptionsMonitor<EmailOptions> emailOptions) : IEmailSender<ApplicationUser>, IAccountEmailSender
{
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        SendAsync(user, email, EmailTypes.ConfirmEmail, confirmationLink);

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        SendAsync(user, email, EmailTypes.PasswordReset, resetLink);

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        SendAsync(user, email, EmailTypes.PasswordResetCode, "account/reset-password",
            new Dictionary<string, string> { ["Code"] = resetCode });

    public Task<bool> SendInvitationAsync(ApplicationUser user, string email, string? setPasswordLink, CancellationToken ct = default) =>
        setPasswordLink is null
            ? SendAsync(user, email, EmailTypes.InvitationWithPassword, "account/login", ct: ct)
            : SendAsync(user, email, EmailTypes.Invitation, setPasswordLink, ct: ct);

    public Task<bool> SendRegistrationAttemptAsync(ApplicationUser owner, string email, CancellationToken ct = default) =>
        SendAsync(owner, email, EmailTypes.RegistrationAttempt, "account/login", ct: ct);

    private Task<bool> SendAsync(ApplicationUser user, string address, string type, string link,
        Dictionary<string, string>? extra = null, CancellationToken ct = default)
    {
        if (!emailOptions.CurrentValue.Enabled)
        {
            return Task.FromResult(false);
        }

        var recipient = EmailRecipient.For(user, address);
        var values = new Dictionary<string, string>(extra ?? [])
        {
            ["Name"] = recipient.DisplayName ?? user.UserName ?? address,
            ["UserName"] = user.UserName ?? address,
        };
        return email.SendAsync(renderer.Render(recipient, type, values, Rebase(link)), ct);
    }

    /// <summary>Path and query of <paramref name="link"/> (absolute or relative) on top of the configured base URL.</summary>
    public string Rebase(string link)
    {
        var relative = Uri.TryCreate(link, UriKind.Absolute, out var absolute)
            ? absolute.PathAndQuery
            : link;
        return app.CurrentValue.Link(relative);
    }
}
