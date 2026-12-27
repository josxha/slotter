namespace Slotter.Components.Shared;

/// <summary>Language a form with translatable fields edits: the content language or one of the translations.</summary>
public sealed record FormLanguage(string Content, string Current)
{
    public bool IsContent => Current == Content;

    public static FormLanguage Start(string contentLanguage) => new(contentLanguage, contentLanguage);
}

/// <summary>Which value of a <see cref="Localization.ContentTranslation"/> a translatable field edits.</summary>
public enum TranslatedPart
{
    Name,
    Description
}
