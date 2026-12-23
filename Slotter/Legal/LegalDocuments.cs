using System.Globalization;
using Microsoft.Extensions.Options;
using Slotter.Localization;

namespace Slotter.Legal;

public enum LegalDocumentKind
{
    LegalNotice,
    PrivacyPolicy,
    TermsOfUse,
}

/// <summary>A configured document as shown in the user menu and on the sign-in pages.</summary>
/// <param name="External">The link leaves Slotter (a configured URL).</param>
public sealed record LegalLink(LegalDocumentKind Kind, string Href, bool External);

/// <summary>
/// The configured legal documents. Markdown files are read and rendered once at startup; a changed file needs a restart, like
/// every other setting. Options are validated before (<see cref="LegalOptionsValidator"/>).
/// </summary>
public sealed class LegalDocuments
{
    public const string PrivacyPolicyPath = "privacy-policy";
    public const string TermsOfUsePath = "terms-of-use";

    private readonly Dictionary<LegalDocumentKind, Dictionary<string, string>> _html = [];

    public LegalDocuments(IOptions<LegalOptions> options, IHostEnvironment environment)
    {
        var value = options.Value;
        var links = new List<LegalLink>();
        if (value.LegalNotice.Url.Length > 0)
        {
            links.Add(new LegalLink(LegalDocumentKind.LegalNotice, value.LegalNotice.Url, External: true));
        }

        Add(LegalDocumentKind.PrivacyPolicy, value.PrivacyPolicy, PrivacyPolicyPath, links, environment);
        Add(LegalDocumentKind.TermsOfUse, value.TermsOfUse, TermsOfUsePath, links, environment);
        Links = links;
    }

    /// <summary>The configured documents in menu order: legal notice, privacy policy, terms of use.</summary>
    public IReadOnlyList<LegalLink> Links { get; }

    public bool HasPrivacyPolicy => Find(LegalDocumentKind.PrivacyPolicy) is not null;

    public bool HasTermsOfUse => Find(LegalDocumentKind.TermsOfUse) is not null;

    /// <summary>New accounts must tick at least one checkbox before they are created.</summary>
    public bool RequiresConfirmation => HasPrivacyPolicy || HasTermsOfUse;

    public LegalLink? Find(LegalDocumentKind kind) => Links.FirstOrDefault(l => l.Kind == kind);

    /// <summary>Rendered HTML of a document given as file, for <paramref name="culture"/> or the default file; null if not a file.</summary>
    public string? Html(LegalDocumentKind kind, CultureInfo culture)
    {
        if (!_html.TryGetValue(kind, out var byCulture))
        {
            return null;
        }

        return byCulture.TryGetValue(culture.TwoLetterISOLanguageName, out var html) ? html : byCulture[""];
    }

    /// <summary>Absolute path of a configured file: relative paths are relative to the content root (without host: the working directory).</summary>
    public static string Resolve(IHostEnvironment? environment, string path) =>
        Path.IsPathRooted(path) ? path : Path.Combine(environment?.ContentRootPath ?? Directory.GetCurrentDirectory(), path);

    private void Add(LegalDocumentKind kind, LegalDocumentOptions document, string path, List<LegalLink> links, IHostEnvironment environment)
    {
        if (document.Url.Length > 0)
        {
            links.Add(new LegalLink(kind, document.Url, External: true));
        }
        else if (document.File.Length > 0)
        {
            var byCulture = new Dictionary<string, string>(StringComparer.Ordinal) { [""] = Render(environment, document.File) };
            foreach (var (culture, file) in document.Files.Where(f => LocalizationExtensions.SupportedCultures.Contains(f.Key)))
            {
                byCulture[culture] = Render(environment, file);
            }

            _html[kind] = byCulture;
            links.Add(new LegalLink(kind, path, External: false));
        }
    }

    private static string Render(IHostEnvironment environment, string file) => LegalMarkdown.ToHtml(File.ReadAllText(Resolve(environment, file)));
}
