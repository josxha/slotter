using Slotter.Authentication;

namespace Slotter.Tests.Authentication;

/// <summary>
/// In-memory <see cref="ILdapDirectory"/>. An entry matches a search when the filter names its user id or its <c>mail</c>
/// (as built by <see cref="LdapAuthenticator.Filter"/>). It ignores <c>Ldap:Filter</c>, so a configured filter is only tested as part of the filter string. <see cref="Down"/> makes every call fail like an unreachable server.
/// </summary>
public sealed class FakeLdapDirectory : ILdapDirectory
{
    private readonly Dictionary<string, (string Password, Dictionary<string, string[]> Attributes)> _entries = new(StringComparer.OrdinalIgnoreCase);

    public bool Down { get; set; }

    /// <summary>Adds or replaces <paramref name="uid"/> with <paramref name="attributes"/> (e.g. <c>mail</c>, <c>sn</c>, <c>memberOf</c>).</summary>
    public void Add(string uid, string password, IReadOnlyDictionary<string, string?> attributes)
    {
        var values = attributes.Where(a => a.Value is not null).ToDictionary(a => a.Key, a => new[] { a.Value! }, StringComparer.OrdinalIgnoreCase);
        values["uid"] = [uid];
        _entries[uid] = (password, values);
    }

    /// <summary>Sets attribute <paramref name="name"/> of <paramref name="uid"/>; null removes it.</summary>
    public void Set(string uid, string name, string? value)
    {
        if (value is null)
        {
            _entries[uid].Attributes.Remove(name);
        }
        else
        {
            _entries[uid].Attributes[name] = [value];
        }
    }

    public static string Dn(string uid) => $"uid={uid},ou=people,dc=example,dc=org";

    public LdapEntry? Find(LdapOptions options, string filter, IReadOnlyCollection<string> attributes)
    {
        if (Down)
        {
            throw new LdapDirectoryException("The directory cannot be reached.");
        }

        foreach (var (uid, entry) in _entries)
        {
            var mail = entry.Attributes.TryGetValue(options.AttributeMapping.Email, out var m) ? m[0] : null;
            if (filter.Contains($"({options.UserIdAttribute}={uid})", StringComparison.OrdinalIgnoreCase)
                || (mail is not null && filter.Contains($"({options.AttributeMapping.Email}={mail})", StringComparison.OrdinalIgnoreCase)))
            {
                return new LdapEntry(Dn(uid), attributes.Where(entry.Attributes.ContainsKey).ToDictionary(a => a, a => entry.Attributes[a], StringComparer.OrdinalIgnoreCase));
            }
        }

        return null;
    }

    public bool CanBind(LdapOptions options, string distinguishedName, string password) =>
        Down ? throw new LdapDirectoryException("The directory cannot be reached.")
            : _entries.Any(e => Dn(e.Key) == distinguishedName && e.Value.Password == password);
}
