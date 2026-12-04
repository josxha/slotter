using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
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
}

/// <summary>Account emails: Identity callbacks (confirmation, password reset) and invitations. Links are passed unencoded.</summary>
public sealed class AccountEmailSender(
    IEmailService email,
    EmailTemplateRenderer renderer,
    NavigationManager navigation) : IEmailSender<ApplicationUser>, IAccountEmailSender
{
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        SendAsync(user, email, EmailTypes.ConfirmEmail, confirmationLink);

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        SendAsync(user, email, EmailTypes.PasswordReset, resetLink);

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        SendAsync(user, email, EmailTypes.PasswordResetCode, navigation.ToAbsoluteUri("account/reset-password").AbsoluteUri,
            new Dictionary<string, string> { ["Code"] = resetCode });

    public Task<bool> SendInvitationAsync(ApplicationUser user, string email, string? setPasswordLink, CancellationToken ct = default) =>
        setPasswordLink is null
            ? SendAsync(user, email, EmailTypes.InvitationWithPassword, navigation.ToAbsoluteUri("account/login").AbsoluteUri, ct: ct)
            : SendAsync(user, email, EmailTypes.Invitation, setPasswordLink, ct: ct);

    private Task<bool> SendAsync(ApplicationUser user, string address, string type, string link,
        Dictionary<string, string>? extra = null, CancellationToken ct = default)
    {
        var recipient = EmailRecipient.For(user, address);
        var values = new Dictionary<string, string>(extra ?? [])
        {
            ["Name"] = recipient.DisplayName ?? user.UserName ?? address,
            ["UserName"] = user.UserName ?? address,
        };
        return email.SendAsync(renderer.Render(recipient, type, values, link), ct);
    }
}
