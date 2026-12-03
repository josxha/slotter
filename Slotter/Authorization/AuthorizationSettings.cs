using Slotter.Data;

namespace Slotter.Authorization;

/// <summary>
/// Authorization settings, bound from the "Authorization" configuration section.
/// </summary>
public sealed class AuthorizationSettings
{
    public const string SectionName = "Authorization";

    /// <summary>
    /// Accounts that get the <see cref="Roles.Administrator"/> role at startup.
    /// Interim until role management exists; the role is only added, never removed.
    /// </summary>
    public List<AdministratorAccount> Administrators { get; set; } = [];
}

/// <summary>
/// An account identified by user name and login method. Email is not used because it is not
/// unique and a local account can claim any address.
/// </summary>
public sealed class AdministratorAccount
{
    public string UserName { get; set; } = "";

    public LoginMethod LoginMethod { get; set; } = LoginMethod.Ldap;
}
