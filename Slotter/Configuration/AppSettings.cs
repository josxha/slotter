using Slotter.Authentication;
using Slotter.Email;
using Slotter.OpeningHours;
using Slotter.Users;

namespace Slotter.Configuration;

/// <summary>
/// Strongly typed view of appsettings.json. Each property maps to a top-level section.
/// Inject <c>IOptions&lt;AppSettings&gt;</c> or the section's own options type (e.g. <c>IOptions&lt;LdapOptions&gt;</c>).
/// </summary>
public sealed class AppSettings
{
    public ConnectionStringsSettings ConnectionStrings { get; set; } = new();

    /// <summary>The "Ldap" section.</summary>
    public LdapOptions Ldap { get; set; } = new();

    /// <summary>The "Oidc" section.</summary>
    public OidcOptions Oidc { get; set; } = new();

    /// <summary>The "App" section.</summary>
    public AppOptions App { get; set; } = new();

    /// <summary>The "CalendarFeeds" section.</summary>
    public Slotter.Calendar.CalendarFeedOptions CalendarFeeds { get; set; } = new();

    /// <summary>The "Accounts" section.</summary>
    public AccountOptions Accounts { get; set; } = new();

    /// <summary>The "Email" section.</summary>
    public EmailOptions Email { get; set; } = new();

    /// <summary>The "Users" section.</summary>
    public UserAttributeOptions Users { get; set; } = new();

    /// <summary>The "OpeningHours" section.</summary>
    public OpeningHoursOptions OpeningHours { get; set; } = new();
}

public sealed class ConnectionStringsSettings
{
    public string DefaultConnection { get; set; } = "";
}
