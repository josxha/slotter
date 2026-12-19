namespace Slotter.Configuration;

/// <summary>Account settings, bound from the "Accounts" configuration section.</summary>
public sealed class AccountOptions
{
    public const string SectionName = "Accounts";

    /// <summary>Whether visitors may register a local account at <c>/account/register</c>.</summary>
    public bool AllowRegistration { get; set; } = true;
}
