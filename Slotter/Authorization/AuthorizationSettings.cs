namespace Slotter.Authorization;

/// <summary>
/// Authorization settings, bound from the "Authorization" configuration section.
/// </summary>
public sealed class AuthorizationSettings
{
    public const string SectionName = "Authorization";

    /// <summary>
    /// Emails of accounts that get the <see cref="Roles.Administrator"/> role at startup.
    /// Interim until role management exists; the role is only added, never removed.
    /// </summary>
    public List<string> AdministratorEmails { get; set; } = [];
}
