using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Slotter.Data;

namespace Slotter.Users;

/// <summary>One custom account attribute, defined in configuration section <c>Users:Attributes</c>.</summary>
public sealed class UserAttributeDefinition
{
    public const int DefaultMaxLength = 256;
    public const int MaxMaxLength = 1024;

    public string Key { get; set; } = "";

    /// <summary>Label used when <see cref="Labels"/> has no entry for the UI language.</summary>
    public string Label { get; set; } = "";

    /// <summary>Labels per language or culture name, e.g. <c>de</c> or <c>de-CH</c>.</summary>
    public Dictionary<string, string> Labels { get; set; } = [];

    /// <summary>A value is required in forms where the attribute is editable.</summary>
    public bool Required { get; set; }

    /// <summary>The user edits the own value on the profile page and at registration.</summary>
    public bool EditableByUser { get; set; }

    public int MaxLength { get; set; } = DefaultMaxLength;

    /// <summary>
    /// The attribute is a dimension of usage statistics and a column of their export. Off by default, as attributes may identify
    /// people (e.g. a student number).
    /// </summary>
    public bool Statistics { get; set; }

    /// <summary>Label for <paramref name="culture"/>: exact culture name, then parent language, then <see cref="Label"/>.</summary>
    public string LabelFor(CultureInfo culture)
    {
        for (var c = culture; !string.IsNullOrEmpty(c.Name); c = c.Parent)
        {
            if (Labels.FirstOrDefault(l => string.Equals(l.Key, c.Name, StringComparison.OrdinalIgnoreCase)).Value is { Length: > 0 } label)
            {
                return label;
            }
        }

        return Label;
    }
}

/// <summary>The <c>Users</c> configuration section.</summary>
public sealed class UserAttributeOptions
{
    public const string SectionName = "Users";

    public List<UserAttributeDefinition> Attributes { get; set; } = [];
}

/// <summary>Provides attribute values for accounts of one sign-in method (LDAP, external provider). Its values are read-only in forms.</summary>
public interface IUserAttributeSource
{
    LoginMethod Method { get; }

    IReadOnlySet<string> Keys { get; }
}

/// <summary>Stored attribute value of an account. Empty values are not stored.</summary>
public sealed class UserAttributeValue
{
    public string UserId { get; set; } = "";

    public string Key { get; set; } = "";

    public string Value { get; set; } = "";
}

/// <summary>Validation of attribute definitions; free of EF Core and UI code.</summary>
public static partial class UserAttributeRules
{
    public const int MaxKeyLength = 64;

    [GeneratedRegex("^[a-z][a-z0-9-]{0,63}$")]
    private static partial Regex KeyPattern();

    public static bool IsValidKey(string? key) => key is not null && KeyPattern().IsMatch(key);

    /// <summary>Configuration errors, each naming the attribute; empty if the definitions are valid.</summary>
    public static IReadOnlyList<string> Validate(IEnumerable<UserAttributeDefinition> definitions)
    {
        var errors = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in definitions)
        {
            if (!IsValidKey(d.Key))
            {
                errors.Add($"Users:Attributes: key \"{d.Key}\" must match ^[a-z][a-z0-9-]{{0,63}}$.");
            }
            else if (!seen.Add(d.Key))
            {
                errors.Add($"Users:Attributes: key \"{d.Key}\" is defined more than once.");
            }

            if (string.IsNullOrWhiteSpace(d.Label))
            {
                errors.Add($"Users:Attributes: attribute \"{d.Key}\" needs a Label.");
            }

            if (d.MaxLength is < 1 or > UserAttributeDefinition.MaxMaxLength)
            {
                errors.Add($"Users:Attributes: MaxLength of \"{d.Key}\" must be between 1 and {UserAttributeDefinition.MaxMaxLength}.");
            }
        }

        return errors;
    }

    /// <summary>Mapping keys that are not defined attributes.</summary>
    public static IReadOnlyList<string> UnknownKeys(IEnumerable<string> mappedKeys, IEnumerable<UserAttributeDefinition> definitions)
    {
        var defined = definitions.Select(d => d.Key).ToHashSet(StringComparer.Ordinal);
        return mappedKeys.Where(k => !defined.Contains(k)).ToList();
    }

    /// <summary>Trimmed value, or null for empty input.</summary>
    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Defined attributes and their sources.</summary>
public sealed class UserAttributeCatalog(IOptions<UserAttributeOptions> options, IEnumerable<IUserAttributeSource> sources)
{
    private readonly IReadOnlyList<IUserAttributeSource> _sources = sources.ToList();

    /// <summary>Definitions in configuration order.</summary>
    public IReadOnlyList<UserAttributeDefinition> Definitions => options.Value.Attributes;

    public UserAttributeDefinition? Find(string key) => Definitions.FirstOrDefault(d => d.Key == key);

    /// <summary>True if the value comes from the sign-in source of <paramref name="method"/> and is read-only.</summary>
    public bool IsSourced(LoginMethod method, string key) => _sources.Any(s => s.Method == method && s.Keys.Contains(key));

    /// <summary>Attributes the user edits on the own profile.</summary>
    public bool IsEditableByUser(LoginMethod method, UserAttributeDefinition definition) =>
        definition.EditableByUser && !IsSourced(method, definition.Key);
}

/// <summary>Reads and writes attribute values within a caller's database context.</summary>
public static class UserAttributeStore
{
    /// <summary>Values of defined attributes; undefined keys stay stored but are not returned.</summary>
    public static async Task<Dictionary<string, string>> GetAsync(ApplicationDbContext db, UserAttributeCatalog catalog, string userId,
        CancellationToken ct = default)
    {
        var defined = catalog.Definitions.Select(d => d.Key).ToList();
        return await db.UserAttributeValues.AsNoTracking()
            .Where(v => v.UserId == userId && defined.Contains(v.Key))
            .ToDictionaryAsync(v => v.Key, v => v.Value, ct);
    }

    /// <summary>
    /// Field errors (<see cref="UserIssueCodes.AttributeRequired"/>, <see cref="UserIssueCodes.AttributeTooLong"/>) for the given values.
    /// Only keys in <paramref name="values"/> are checked for length. Required applies to the keys in <paramref name="requiredKeys"/>:
    /// all of them on create (<paramref name="partial"/> false), only those present in <paramref name="values"/> on a partial update.
    /// </summary>
    public static List<UserIssue> Validate(UserAttributeCatalog catalog, IReadOnlyDictionary<string, string?> values, IEnumerable<string> requiredKeys,
        bool partial)
    {
        var issues = new List<UserIssue>();
        foreach (var (key, raw) in values)
        {
            if (catalog.Find(key) is not { } definition)
            {
                issues.Add(new UserIssue(UserIssueCodes.AttributeUnknown, UserFields.Attribute(key)));
            }
            else if (UserAttributeRules.Clean(raw) is { } value && value.Length > definition.MaxLength)
            {
                issues.Add(new UserIssue(UserIssueCodes.AttributeTooLong, UserFields.Attribute(key)));
            }
        }

        foreach (var key in requiredKeys.Where(k => !partial || values.ContainsKey(k)))
        {
            if (UserAttributeRules.Clean(values.GetValueOrDefault(key)) is null)
            {
                issues.Add(new UserIssue(UserIssueCodes.AttributeRequired, UserFields.Attribute(key)));
            }
        }

        return issues;
    }

    /// <summary>
    /// Sets the given values (empty removes) on tracked entities; the caller saves. Returns the changed keys.
    /// Values must be validated first.
    /// </summary>
    public static async Task<List<string>> ApplyAsync(ApplicationDbContext db, string userId, IReadOnlyDictionary<string, string?> values,
        CancellationToken ct = default)
    {
        var keys = values.Keys.ToList();
        var stored = await db.UserAttributeValues.Where(v => v.UserId == userId && keys.Contains(v.Key)).ToDictionaryAsync(v => v.Key, ct);
        var changed = new List<string>();
        foreach (var (key, raw) in values)
        {
            var value = UserAttributeRules.Clean(raw);
            stored.TryGetValue(key, out var existing);
            if (value is null)
            {
                if (existing is not null)
                {
                    db.UserAttributeValues.Remove(existing);
                    changed.Add(key);
                }
            }
            else if (existing is null)
            {
                db.UserAttributeValues.Add(new UserAttributeValue { UserId = userId, Key = key, Value = value });
                changed.Add(key);
            }
            else if (existing.Value != value)
            {
                existing.Value = value;
                changed.Add(key);
            }
        }

        return changed;
    }
}

/// <summary>Start validation of <c>Users:Attributes</c> with one message per problem.</summary>
public sealed class UserAttributeOptionsValidator : IValidateOptions<UserAttributeOptions>
{
    public ValidateOptionsResult Validate(string? name, UserAttributeOptions options) =>
        UserAttributeRules.Validate(options.Attributes) is { Count: > 0 } errors ? ValidateOptionsResult.Fail(errors) : ValidateOptionsResult.Success;
}
