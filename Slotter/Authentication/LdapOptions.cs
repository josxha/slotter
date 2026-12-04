namespace Slotter.Authentication;

/// <summary>
/// LDAP sign-in settings, bound from the "Ldap" configuration section.
/// LDAP is disabled unless <see cref="Enabled"/> is true and <see cref="Host"/> is set.
/// </summary>
public sealed class LdapOptions
{
    public const string SectionName = "Ldap";

    public bool Enabled { get; set; }

    public string Host { get; set; } = "";

    public int Port { get; set; } = 636;

    /// <summary>Use LDAPS (TLS from the start, usually port 636). The server certificate is validated.</summary>
    public bool UseSsl { get; set; } = true;

    /// <summary>Upgrade a plain connection (usually port 389) with StartTLS. Cannot be combined with <see cref="UseSsl"/>.</summary>
    public bool StartTls { get; set; }

    /// <summary>DN used to search for users. Leave empty for an anonymous bind.</summary>
    public string BindDn { get; set; } = "";

    public string BindPassword { get; set; } = "";

    public string BaseDn { get; set; } = "";

    /// <summary>Additional filter combined with the user id match, e.g. <c>(objectclass=posixaccount)</c>.</summary>
    public string Filter { get; set; } = "";

    /// <summary>LDAP attribute that holds the login name, e.g. <c>uid</c>.</summary>
    public string UserIdAttribute { get; set; } = "uid";

    /// <summary>If set, the user's <c>memberOf</c> must contain this group DN.</summary>
    public string RequiredGroup { get; set; } = "";

    /// <summary>Allow local database sign-in when the user is not found in the directory.</summary>
    public bool FallbackToLocalWhenUserNotFound { get; set; } = true;

    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>LDAP attribute names for the synced user properties.</summary>
    public LdapAttributeMapping AttributeMapping { get; set; } = new();
}

public sealed class LdapAttributeMapping
{
    public string FirstName { get; set; } = "givenName";
    public string LastName { get; set; } = "sn";
    public string Email { get; set; } = "mail";

    /// <summary>Custom attribute key (<c>Users:Attributes</c>) → LDAP attribute name. Mapped values are read-only and synced on sign-in.</summary>
    public Dictionary<string, string> Attributes { get; set; } = [];
}
