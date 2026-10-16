using System.DirectoryServices.Protocols;
using System.Net;
using System.Text;
using Microsoft.Extensions.Options;

namespace Slotter.Authentication;

public enum LdapAuthStatus
{
    Disabled,
    UserNotFound,
    InvalidCredentials,
    NotInRequiredGroup,
    Succeeded,
    Error
}

public sealed record LdapUserInfo(
    string UserName,
    string? FirstName,
    string? LastName,
    string? Email,
    string? PhoneNumber,
    string? Office,
    string? Title);

public sealed record LdapAuthResult(LdapAuthStatus Status, LdapUserInfo? User = null);

/// <summary>
/// Verifies credentials against the configured LDAP directory: searches the user by id,
/// then binds with the found DN and the supplied password.
/// </summary>
public sealed class LdapAuthenticator(IOptionsMonitor<LdapOptions> optionsMonitor, ILogger<LdapAuthenticator> logger)
{
    public bool IsEnabled => optionsMonitor.CurrentValue is { Enabled: true, Host.Length: > 0 };

    public bool FallbackToLocalWhenUserNotFound => optionsMonitor.CurrentValue.FallbackToLocalWhenUserNotFound;

    /// <param name="userName">User id or email address.</param>
    public Task<LdapAuthResult> AuthenticateAsync(string userName, string password) =>
        Task.Run(() => Authenticate(userName, password));

    private LdapAuthResult Authenticate(string userName, string password)
    {
        var options = optionsMonitor.CurrentValue;
        if (!IsEnabled)
        {
            return new(LdapAuthStatus.Disabled);
        }

        // An empty password would be an unauthenticated bind and always "succeed".
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
        {
            return new(LdapAuthStatus.InvalidCredentials);
        }

        try
        {
            using var connection = CreateConnection(options);
            if (string.IsNullOrEmpty(options.BindDn))
            {
                connection.AuthType = AuthType.Anonymous;
                connection.Bind();
            }
            else
            {
                connection.Bind(new NetworkCredential(options.BindDn, options.BindPassword));
            }

            var map = options.AttributeMapping;
            // Match the login against the user id or the email attribute.
            var login = EscapeFilterValue(userName.Trim());
            var userFilter = string.IsNullOrEmpty(map.Email)
                ? $"({options.UserIdAttribute}={login})"
                : $"(|({options.UserIdAttribute}={login})({map.Email}={login}))";
            var filter = string.IsNullOrWhiteSpace(options.Filter) ? userFilter : $"(&{options.Filter}{userFilter})";
            var search = new SearchRequest(options.BaseDn, filter, SearchScope.Subtree,
                options.UserIdAttribute, map.FirstName, map.LastName, map.Email, map.PhoneNumber, map.Office, map.Title, "memberOf");
            var response = (SearchResponse)connection.SendRequest(search);

            if (response.Entries.Count == 0)
            {
                return new(LdapAuthStatus.UserNotFound);
            }

            var entry = response.Entries[0];

            try
            {
                using var userConnection = CreateConnection(options);
                userConnection.Bind(new NetworkCredential(entry.DistinguishedName, password));
            }
            catch (LdapException ex) when (ex.ErrorCode == 49) // invalidCredentials
            {
                return new(LdapAuthStatus.InvalidCredentials);
            }

            if (!string.IsNullOrWhiteSpace(options.RequiredGroup) &&
                !GetValues(entry, "memberOf").Contains(options.RequiredGroup, StringComparer.OrdinalIgnoreCase))
            {
                return new(LdapAuthStatus.NotInRequiredGroup);
            }

            return new(LdapAuthStatus.Succeeded, new LdapUserInfo(
                GetValue(entry, options.UserIdAttribute) ?? userName.Trim(),
                GetValue(entry, map.FirstName),
                GetValue(entry, map.LastName),
                GetValue(entry, map.Email),
                GetValue(entry, map.PhoneNumber),
                GetValue(entry, map.Office),
                GetValue(entry, map.Title)));
        }
        catch (Exception ex) when (ex is LdapException or DirectoryOperationException)
        {
            logger.LogError(ex, "LDAP authentication against {Host} failed.", options.Host);
            return new(LdapAuthStatus.Error);
        }
    }

    private static LdapConnection CreateConnection(LdapOptions options)
    {
        var connection = new LdapConnection(new LdapDirectoryIdentifier(options.Host, options.Port))
        {
            AuthType = AuthType.Basic,
            Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
        };
        connection.SessionOptions.ProtocolVersion = 3;
        connection.SessionOptions.SecureSocketLayer = options.UseSsl;
        if (options.StartTls && !options.UseSsl)
        {
            connection.SessionOptions.StartTransportLayerSecurity(null);
        }

        return connection;
    }

    private static string? GetValue(SearchResultEntry entry, string attribute) =>
        GetValues(entry, attribute).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static string[] GetValues(SearchResultEntry entry, string attribute) =>
        string.IsNullOrEmpty(attribute) || !entry.Attributes.Contains(attribute)
            ? []
            : (string[])entry.Attributes[attribute].GetValues(typeof(string));

    /// <summary>Escapes a value for use in an LDAP search filter (RFC 4515).</summary>
    private static string EscapeFilterValue(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            sb.Append(c switch
            {
                '\\' => @"\5c",
                '*' => @"\2a",
                '(' => @"\28",
                ')' => @"\29",
                '\0' => @"\00",
                _ => c.ToString()
            });
        }

        return sb.ToString();
    }
}
