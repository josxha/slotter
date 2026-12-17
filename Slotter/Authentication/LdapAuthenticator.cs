using System.Diagnostics.CodeAnalysis;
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
    IReadOnlyDictionary<string, string?> Attributes);

public sealed record LdapAuthResult(LdapAuthStatus Status, LdapUserInfo? User = null);

/// <summary>An entry found in the directory: its distinguished name and the requested attributes (name → values).</summary>
public sealed record LdapEntry(string DistinguishedName, IReadOnlyDictionary<string, string[]> Attributes);

/// <summary>Thrown by <see cref="ILdapDirectory"/> when the directory cannot be reached or rejects the service account.</summary>
public sealed class LdapDirectoryException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Access to the LDAP directory: the only part of LDAP sign-in that talks to the server.</summary>
public interface ILdapDirectory
{
    /// <summary>
    /// Binds with <see cref="LdapOptions.BindDn"/> (anonymously if empty), searches below <see cref="LdapOptions.BaseDn"/> with
    /// <paramref name="filter"/> and returns the first entry with <paramref name="attributes"/>, or null.
    /// </summary>
    LdapEntry? Find(LdapOptions options, string filter, IReadOnlyCollection<string> attributes);

    /// <summary>Whether <paramref name="distinguishedName"/> can bind with <paramref name="password"/>.</summary>
    bool CanBind(LdapOptions options, string distinguishedName, string password);
}

/// <summary>
/// Verifies credentials against the configured LDAP directory: searches the user by id or email, then binds with the found DN and
/// the supplied password, and checks the required group.
/// </summary>
public sealed class LdapAuthenticator(IOptionsMonitor<LdapOptions> optionsMonitor, ILdapDirectory directory, ILogger<LdapAuthenticator> logger)
{
    public bool IsEnabled => optionsMonitor.CurrentValue is { Enabled: true, Host.Length: > 0 };

    public bool FallbackToLocalWhenUserNotFound => optionsMonitor.CurrentValue.FallbackToLocalWhenUserNotFound;

    /// <param name="userName">User id or email address.</param>
    public Task<LdapAuthResult> AuthenticateAsync(string userName, string password) =>
        Task.Run(() => Authenticate(userName, password));

    /// <summary>Search filter for <paramref name="login"/>: the user id or the email attribute, within <see cref="LdapOptions.Filter"/>.</summary>
    public static string Filter(LdapOptions options, string login)
    {
        var value = EscapeFilterValue(login.Trim());
        var map = options.AttributeMapping;
        var userFilter = string.IsNullOrEmpty(map.Email)
            ? $"({options.UserIdAttribute}={value})"
            : $"(|({options.UserIdAttribute}={value})({map.Email}={value}))";
        return string.IsNullOrWhiteSpace(options.Filter) ? userFilter : $"(&{options.Filter}{userFilter})";
    }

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
            var map = options.AttributeMapping;
            string[] requested = [options.UserIdAttribute, map.FirstName, map.LastName, map.Email, "memberOf", .. map.Attributes.Values];
            var entry = directory.Find(options, Filter(options, userName), requested.Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
            if (entry is null)
            {
                return new(LdapAuthStatus.UserNotFound);
            }

            if (!directory.CanBind(options, entry.DistinguishedName, password))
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
                map.Attributes.ToDictionary(a => a.Key, a => GetValue(entry, a.Value))));
        }
        catch (LdapDirectoryException ex)
        {
            logger.LogError(ex, "LDAP authentication against {Host} failed.", options.Host);
            return new(LdapAuthStatus.Error);
        }
    }

    private static string? GetValue(LdapEntry entry, string attribute) =>
        GetValues(entry, attribute).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private static string[] GetValues(LdapEntry entry, string attribute) =>
        string.IsNullOrEmpty(attribute) || !entry.Attributes.TryGetValue(attribute, out var values) ? [] : values;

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

/// <summary>
/// <see cref="ILdapDirectory"/> on System.DirectoryServices.Protocols. Needs a directory server, so tests use a fake instead and it is
/// excluded from code coverage.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class LdapDirectory : ILdapDirectory
{
    public LdapEntry? Find(LdapOptions options, string filter, IReadOnlyCollection<string> attributes)
    {
        try
        {
            using var connection = Connect(options);
            if (string.IsNullOrEmpty(options.BindDn))
            {
                connection.AuthType = AuthType.Anonymous;
                connection.Bind();
            }
            else
            {
                connection.Bind(new NetworkCredential(options.BindDn, options.BindPassword));
            }

            var response = (SearchResponse)connection.SendRequest(new SearchRequest(options.BaseDn, filter, SearchScope.Subtree, attributes.ToArray()));
            if (response.Entries.Count == 0)
            {
                return null;
            }

            var entry = response.Entries[0];
            return new LdapEntry(entry.DistinguishedName, attributes
                .Where(a => entry.Attributes.Contains(a))
                .ToDictionary(a => a, a => (string[])entry.Attributes[a].GetValues(typeof(string)), StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is LdapException or DirectoryOperationException)
        {
            throw new LdapDirectoryException("LDAP search failed.", ex);
        }
    }

    public bool CanBind(LdapOptions options, string distinguishedName, string password)
    {
        try
        {
            using var connection = Connect(options);
            connection.Bind(new NetworkCredential(distinguishedName, password));
            return true;
        }
        catch (LdapException ex) when (ex.ErrorCode == 49) // invalidCredentials
        {
            return false;
        }
        catch (Exception ex) when (ex is LdapException or DirectoryOperationException)
        {
            throw new LdapDirectoryException("LDAP bind failed.", ex);
        }
    }

    private static LdapConnection Connect(LdapOptions options)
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
}
