using System.Globalization;
using Microsoft.Extensions.Options;
using Slotter.Users;

namespace Slotter.Bookings;

public enum BookingAttributeType
{
    Text,
    Checkbox,
    Select,

    /// <summary>Items to check, e.g. parts of a lent device; only for feedback fields (see <see cref="BookingField"/>).</summary>
    Checklist,
}

/// <summary>A choice of a <see cref="BookingAttributeType.Select"/> attribute.</summary>
public sealed class BookingAttributeChoice
{
    /// <summary>Stored value.</summary>
    public string Value { get; set; } = "";

    /// <summary>Label used when <see cref="Labels"/> has no entry for the UI language; the value if empty.</summary>
    public string Label { get; set; } = "";

    public Dictionary<string, string> Labels { get; set; } = [];

    public string LabelFor(CultureInfo culture) => BookingAttributeRules.Localize(Labels, culture, Label.Length > 0 ? Label : Value);
}

/// <summary>A field asked on every booking, defined in configuration section <c>Bookings:Attributes</c>.</summary>
public sealed class BookingAttributeDefinition
{
    public const int DefaultMaxLength = 200;
    public const int MaxMaxLength = 2000;

    public string Key { get; set; } = "";

    public string Label { get; set; } = "";

    /// <summary>Labels per language or culture name, e.g. <c>de</c>.</summary>
    public Dictionary<string, string> Labels { get; set; } = [];

    public BookingAttributeType Type { get; set; }

    /// <summary>Text and select need a value; a checkbox must be checked.</summary>
    public bool Required { get; set; }

    /// <summary>Optional http(s) link shown on the label, e.g. terms of use.</summary>
    public string? Url { get; set; }

    /// <summary>Maximum length of a text value.</summary>
    public int MaxLength { get; set; } = DefaultMaxLength;

    public List<BookingAttributeChoice> Choices { get; set; } = [];

    public string LabelFor(CultureInfo culture) => BookingAttributeRules.Localize(Labels, culture, Label);
}

/// <summary>The <c>Bookings</c> configuration section.</summary>
public sealed class BookingsOptions
{
    public const string SectionName = "Bookings";
    public const int MaxReminderLeadMinutes = 525_600;

    /// <summary>Minutes before the start at which the reminder is sent; 0 disables reminders.</summary>
    public int ReminderLeadMinutes { get; set; } = 1440;

    public List<BookingAttributeDefinition> Attributes { get; set; } = [];
}

/// <summary>Validation of booking attribute definitions and values; free of EF Core and UI code.</summary>
public static class BookingAttributeRules
{
    public const string True = "true";
    public const string False = "false";

    /// <summary>Configuration errors, each naming the attribute; empty if the options are valid.</summary>
    public static IReadOnlyList<string> Validate(BookingsOptions options)
    {
        var errors = new List<string>();
        if (options.ReminderLeadMinutes is < 0 or > BookingsOptions.MaxReminderLeadMinutes)
        {
            errors.Add($"Bookings:ReminderLeadMinutes must be between 0 and {BookingsOptions.MaxReminderLeadMinutes}.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in options.Attributes)
        {
            if (!UserAttributeRules.IsValidKey(d.Key))
            {
                errors.Add($"Bookings:Attributes: key \"{d.Key}\" must match ^[a-z][a-z0-9-]{{0,63}}$.");
            }
            else if (!seen.Add(d.Key))
            {
                errors.Add($"Bookings:Attributes: key \"{d.Key}\" is defined more than once.");
            }

            if (string.IsNullOrWhiteSpace(d.Label))
            {
                errors.Add($"Bookings:Attributes: attribute \"{d.Key}\" needs a Label.");
            }

            if (!Enum.IsDefined(d.Type) || d.Type == BookingAttributeType.Checklist)
            {
                errors.Add($"Bookings:Attributes: Type of \"{d.Key}\" must be text, checkbox or select.");
            }

            if (d.Url is { Length: > 0 } url && !IsHttpUrl(url))
            {
                errors.Add($"Bookings:Attributes: Url of \"{d.Key}\" must be an absolute http or https URL.");
            }

            if (d.Type == BookingAttributeType.Text && d.MaxLength is < 1 or > BookingAttributeDefinition.MaxMaxLength)
            {
                errors.Add($"Bookings:Attributes: MaxLength of \"{d.Key}\" must be between 1 and {BookingAttributeDefinition.MaxMaxLength}.");
            }

            if (d.Type == BookingAttributeType.Select)
            {
                if (d.Choices.Count == 0)
                {
                    errors.Add($"Bookings:Attributes: select \"{d.Key}\" needs at least one choice.");
                }
                else if (d.Choices.Any(c => string.IsNullOrWhiteSpace(c.Value)))
                {
                    errors.Add($"Bookings:Attributes: every choice of \"{d.Key}\" needs a Value.");
                }
                else if (d.Choices.Select(c => c.Value).Distinct(StringComparer.Ordinal).Count() != d.Choices.Count)
                {
                    errors.Add($"Bookings:Attributes: choice values of \"{d.Key}\" must be unique.");
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// Field problems for the entered values (key → raw value). Keys without a definition are ignored;
    /// a checkbox counts as checked for <see cref="True"/> only.
    /// </summary>
    public static List<BookingProblem> Check(IEnumerable<BookingAttributeDefinition> definitions, IReadOnlyDictionary<string, string?> values)
    {
        var problems = new List<BookingProblem>();
        foreach (var d in definitions)
        {
            var value = Clean(values.GetValueOrDefault(d.Key));
            var field = BookingFields.Attribute(d.Key);
            switch (d.Type)
            {
                case BookingAttributeType.Checkbox:
                    if (value is not null and not True and not False)
                    {
                        problems.Add(new(BookingProblemCode.AttributeInvalid, Field: field));
                    }
                    else if (d.Required && value != True)
                    {
                        problems.Add(new(BookingProblemCode.AttributeRequired, Field: field));
                    }

                    break;
                case BookingAttributeType.Checklist:
                    if (value is not null && (ChecklistItems(value) is not { } items || items.Any(i => !d.Choices.Any(c => c.Value == i))))
                    {
                        problems.Add(new(BookingProblemCode.AttributeInvalid, Field: field));
                    }

                    break;
                case BookingAttributeType.Select:
                    if (value is null)
                    {
                        if (d.Required)
                        {
                            problems.Add(new(BookingProblemCode.AttributeRequired, Field: field));
                        }
                    }
                    else if (d.Choices.All(c => c.Value != value))
                    {
                        problems.Add(new(BookingProblemCode.AttributeInvalid, Field: field));
                    }

                    break;
                default:
                    if (value is null)
                    {
                        if (d.Required)
                        {
                            problems.Add(new(BookingProblemCode.AttributeRequired, Field: field));
                        }
                    }
                    else if (value.Length > d.MaxLength)
                    {
                        problems.Add(new(BookingProblemCode.AttributeTooLong, Field: field, Count: d.MaxLength));
                    }

                    break;
            }
        }

        return problems;
    }

    /// <summary>Stored values for checked input: labels in <paramref name="culture"/>; checkboxes always, others only if given.</summary>
    public static List<BookingAttributeValue> Resolve(
        IEnumerable<BookingAttributeDefinition> definitions, IReadOnlyDictionary<string, string?> values, CultureInfo culture)
    {
        var result = new List<BookingAttributeValue>();
        var position = 0;
        foreach (var d in definitions)
        {
            position++;
            var value = Clean(values.GetValueOrDefault(d.Key));
            if (d.Type == BookingAttributeType.Checkbox)
            {
                value = value == True ? True : False;
            }

            if (value is null)
            {
                continue;
            }

            result.Add(new BookingAttributeValue
            {
                Key = d.Key,
                Position = position,
                Label = d.LabelFor(culture),
                Type = d.Type,
                Value = value,
                ValueLabel = d.Type == BookingAttributeType.Select ? d.Choices.First(c => c.Value == value).LabelFor(culture) : null,
            });
        }

        return result;
    }

    /// <summary>Checked items of a checklist value (JSON array of strings); null if it is no such array.</summary>
    public static List<string>? ChecklistItems(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<string>>(value) is { } items && items.All(i => i is not null) ? items : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    /// <summary>Checklist value of <paramref name="checkedItems"/> in the order of <paramref name="items"/>.</summary>
    public static string ChecklistValue(IEnumerable<string> items, IEnumerable<string> checkedItems)
    {
        var set = checkedItems.ToHashSet(StringComparer.Ordinal);
        return System.Text.Json.JsonSerializer.Serialize(items.Where(set.Contains).Distinct().ToList());
    }

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Label for <paramref name="culture"/>: exact culture name, then parent language, then <paramref name="fallback"/>.</summary>
    public static string Localize(IReadOnlyDictionary<string, string> labels, CultureInfo culture, string fallback)
    {
        for (var c = culture; !string.IsNullOrEmpty(c.Name); c = c.Parent)
        {
            if (labels.FirstOrDefault(l => string.Equals(l.Key, c.Name, StringComparison.OrdinalIgnoreCase)).Value is { Length: > 0 } label)
            {
                return label;
            }
        }

        return fallback;
    }

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

/// <summary>Start validation of the <c>Bookings</c> section with one message per problem.</summary>
public sealed class BookingsOptionsValidator : IValidateOptions<BookingsOptions>
{
    public ValidateOptionsResult Validate(string? name, BookingsOptions options) =>
        BookingAttributeRules.Validate(options) is { Count: > 0 } errors ? ValidateOptionsResult.Fail(errors) : ValidateOptionsResult.Success;
}
