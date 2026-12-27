using System.Globalization;

namespace Slotter.Localization;

/// <summary>Translation of a translatable item into one language; null or empty fields fall back to the content-language value.</summary>
public sealed record ContentTranslation(string? Name = null, string? Description = null)
{
    public bool IsEmpty => string.IsNullOrEmpty(Name) && string.IsNullOrEmpty(Description);
}

/// <summary>
/// Content that staff enter with optional translations. <see cref="Name"/> and <see cref="Description"/> hold the value in the content
/// language (<c>App:ContentLanguage</c>); <see cref="Translations"/> holds the other languages by culture name (e.g. <c>de</c>).
/// </summary>
public interface ITranslatable
{
    string Name { get; }

    string? Description { get; }

    Dictionary<string, ContentTranslation> Translations { get; }
}

/// <summary>Resolves the text of translatable content shown in the current UI culture.</summary>
public static class Localized
{
    /// <summary>Name in the current UI language: its translation, else the content-language value.</summary>
    public static string LocalName(this ITranslatable item) => Name(item, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    /// <summary>Description in the current UI language: its translation, else the content-language value.</summary>
    public static string? LocalDescription(this ITranslatable item) =>
        Description(item, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public static string Name(ITranslatable item, string culture) =>
        item.Translations.TryGetValue(culture, out var t) && !string.IsNullOrEmpty(t.Name) ? t.Name : item.Name;

    /// <summary>Name in the current UI language from a content-language <paramref name="name"/> and its <paramref name="translations"/>.</summary>
    public static string LocalName(string name, IReadOnlyDictionary<string, ContentTranslation> translations) =>
        Name(name, translations, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    /// <summary>Name in <paramref name="culture"/> from a content-language <paramref name="name"/> and its <paramref name="translations"/>.</summary>
    public static string Name(string name, IReadOnlyDictionary<string, ContentTranslation> translations, string culture) =>
        translations.TryGetValue(culture, out var t) && !string.IsNullOrEmpty(t.Name) ? t.Name : name;

    public static string? Description(ITranslatable item, string culture) =>
        item.Translations.TryGetValue(culture, out var t) && !string.IsNullOrEmpty(t.Description) ? t.Description : item.Description;

    /// <summary>Translated names by culture, for snapshots that keep the name of an item at a point in time (e.g. bookings).</summary>
    public static Dictionary<string, string> NameSnapshot(ITranslatable item) =>
        item.Translations.Where(p => !string.IsNullOrEmpty(p.Value.Name)).ToDictionary(p => p.Key, p => p.Value.Name!);

    /// <summary>A snapshot text in the current UI language: its translation from <paramref name="translations"/>, else <paramref name="value"/>.</summary>
    public static string Pick(string value, IReadOnlyDictionary<string, string>? translations) =>
        Pick(value, translations, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    /// <summary>The translation of a snapshot into <paramref name="culture"/>, else <paramref name="value"/>.</summary>
    public static string Pick(string value, IReadOnlyDictionary<string, string>? translations, string culture) =>
        translations is not null && translations.TryGetValue(culture, out var t) && t.Length > 0 ? t : value;

    /// <summary>Deep copy, e.g. for copies of an item.</summary>
    public static Dictionary<string, ContentTranslation> Copy(Dictionary<string, ContentTranslation> translations) =>
        translations.ToDictionary(p => p.Key, p => p.Value);

    /// <summary>Copy with <paramref name="rename"/> applied to every translated name inside a culture scope of its language.</summary>
    public static Dictionary<string, ContentTranslation> CopyRenamed(Dictionary<string, ContentTranslation> translations, Func<string, string> rename) =>
        translations.ToDictionary(p => p.Key, p =>
        {
            if (string.IsNullOrEmpty(p.Value.Name) || LocalizationExtensions.Supported(p.Key) is not { } culture)
            {
                return p.Value;
            }

            using var scope = CultureScope.Use(culture);
            return p.Value with { Name = rename(p.Value.Name) };
        });
}

/// <summary>A problem with one translation: the field (<c>Name</c> or <c>Description</c>) and its culture.</summary>
public sealed record TranslationProblem(string Field, string Culture, TranslationProblemKind Kind);

public enum TranslationProblemKind
{
    TooLong,
}

/// <summary>Cleans and checks translations before they are saved.</summary>
public static class TranslationRules
{
    public const string NameField = "Name";
    public const string DescriptionField = "Description";

    /// <summary>Field key of a translation, as used for form errors: e.g. <c>Name:de</c>.</summary>
    public static string Key(string field, string culture) => $"{field}:{culture}";

    /// <summary>Culture of a translation field key (<c>Name:de</c> → <c>de</c>); null for keys of content-language fields.</summary>
    public static string? CultureOf(string key) => key.LastIndexOf(':') is var i and >= 0 ? key[(i + 1)..] : null;

    /// <summary>
    /// Trims all values, drops empty translations and those for <paramref name="contentLanguage"/> or unsupported cultures, and checks
    /// lengths.
    /// <paramref name="descriptionMaxLength"/> null: the item has no description; any given description is dropped.
    /// </summary>
    public static (Dictionary<string, ContentTranslation> Clean, List<TranslationProblem> Problems) Normalize(
        IReadOnlyDictionary<string, ContentTranslation>? translations, string contentLanguage, int nameMaxLength, int? descriptionMaxLength)
    {
        var clean = new Dictionary<string, ContentTranslation>();
        var problems = new List<TranslationProblem>();
        foreach (var (culture, translation) in translations ?? new Dictionary<string, ContentTranslation>())
        {
            if (culture == contentLanguage || !LocalizationExtensions.SupportedCultures.Contains(culture))
            {
                continue;
            }

            var name = Trimmed(translation.Name);
            var description = descriptionMaxLength is null ? null : Trimmed(translation.Description);
            if (name is null && description is null)
            {
                continue;
            }

            if (name?.Length > nameMaxLength)
            {
                problems.Add(new TranslationProblem(NameField, culture, TranslationProblemKind.TooLong));
            }

            if (description?.Length > descriptionMaxLength)
            {
                problems.Add(new TranslationProblem(DescriptionField, culture, TranslationProblemKind.TooLong));
            }

            clean[culture] = new ContentTranslation(name, description);
        }

        return (clean, problems);
    }

    /// <summary>
    /// Cultures other than <paramref name="contentLanguage"/> in which the name of <paramref name="item"/>, as shown in that language,
    /// equals (normalized) the name of one of <paramref name="others"/> shown in that language.
    /// </summary>
    public static List<string> DuplicateNameCultures(ITranslatable item, IEnumerable<ITranslatable> others, string contentLanguage)
    {
        var list = others.ToList();
        var duplicates = new List<string>();
        foreach (var culture in LocalizationExtensions.SupportedCultures.Where(c => c != contentLanguage))
        {
            var name = Normalize(Localized.Name(item, culture));
            if (list.Any(o => Normalize(Localized.Name(o, culture)) == name))
            {
                duplicates.Add(culture);
            }
        }

        return duplicates;
    }

    /// <summary>
    /// Fields of <paramref name="item"/> with a content-language value and no translation into <paramref name="culture"/>.
    /// </summary>
    public static IEnumerable<string> MissingFields(string? name, string? description, IReadOnlyDictionary<string, ContentTranslation> translations,
        string culture, bool hasDescription = true)
    {
        translations.TryGetValue(culture, out var t);
        if (!string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(t?.Name))
        {
            yield return NameField;
        }

        if (hasDescription && !string.IsNullOrWhiteSpace(description) && string.IsNullOrWhiteSpace(t?.Description))
        {
            yield return DescriptionField;
        }
    }

    private static string Normalize(string name) => name.Trim().ToUpperInvariant();

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
