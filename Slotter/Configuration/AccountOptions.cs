namespace Slotter.Configuration;

/// <summary>Account settings, bound from the "Accounts" configuration section.</summary>
public sealed class AccountOptions
{
    public const string SectionName = "Accounts";

    /// <summary>Whether visitors may register a local account at <c>/account/register</c>.</summary>
    public bool AllowRegistration { get; set; } = true;

    /// <summary>Whether passwords stored in Slotter sign users in. False also turns off registration and password reset.</summary>
    public bool AllowLocalSignIn { get; set; } = true;

    /// <summary>Self-registration is possible: allowed and local sign-in on, as registered accounts sign in with a password.</summary>
    public bool RegistrationAllowed => AllowRegistration && AllowLocalSignIn;
}
