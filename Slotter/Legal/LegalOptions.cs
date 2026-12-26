namespace Slotter.Legal;

/// <summary>Legal notice, privacy policy and terms of use, bound from the "Legal" configuration section. All optional.</summary>
public sealed class LegalOptions
{
    public const string SectionName = "Legal";

    public LegalNoticeOptions LegalNotice { get; set; } = new();

    public LegalDocumentOptions PrivacyPolicy { get; set; } = new();

    public LegalDocumentOptions TermsOfUse { get; set; } = new();
}

public sealed class LegalNoticeOptions
{
    /// <summary>Absolute http or https URL of the operator's legal notice.</summary>
    public string Url { get; set; } = "";
}

/// <summary>A document given either as URL or as Markdown file, with optional files per UI language.</summary>
public sealed class LegalDocumentOptions
{
    /// <summary>Absolute http or https URL. Excludes <see cref="File"/>.</summary>
    public string Url { get; set; } = "";

    /// <summary>Markdown file shown on Slotter's own page; relative paths are relative to the content root.</summary>
    public string File { get; set; } = "";

    /// <summary>Markdown file per UI culture (e.g. <c>de</c>); falls back to <see cref="File"/>.</summary>
    public Dictionary<string, string> Files { get; set; } = [];
}
