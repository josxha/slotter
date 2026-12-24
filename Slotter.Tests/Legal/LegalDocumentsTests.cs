using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Legal;

namespace Slotter.Tests.Legal;

public sealed class LegalDocumentsTests : IDisposable
{
    private readonly LegalTestFiles _files = new();

    public void Dispose() => _files.Dispose();

    [Fact]
    public void Links_in_menu_order_with_targets()
    {
        var terms = _files.Write("terms.md", "# Terms");
        using var sp = _files.Build(new()
        {
            ["Legal:TermsOfUse:File"] = terms,
            ["Legal:PrivacyPolicy:Url"] = "https://example.org/privacy",
            ["Legal:LegalNotice:Url"] = "https://example.org/imprint",
        });
        var documents = sp.GetRequiredService<LegalDocuments>();

        Assert.Equal(
            [
                new LegalLink(LegalDocumentKind.LegalNotice, "https://example.org/imprint", true),
                new LegalLink(LegalDocumentKind.PrivacyPolicy, "https://example.org/privacy", true),
                new LegalLink(LegalDocumentKind.TermsOfUse, "terms-of-use", false),
            ],
            documents.Links);
        Assert.True(documents.HasPrivacyPolicy && documents.HasTermsOfUse && documents.RequiresConfirmation);
        Assert.Null(documents.Html(LegalDocumentKind.PrivacyPolicy, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Language_file_with_fallback_to_default_file()
    {
        var file = _files.Write("terms.md", "# Terms of use");
        var german = _files.Write("terms.de.md", "# Nutzungsbedingungen");
        using var sp = _files.Build(new() { ["Legal:TermsOfUse:File"] = file, ["Legal:TermsOfUse:Files:de"] = german });
        var documents = sp.GetRequiredService<LegalDocuments>();

        Assert.Contains("Nutzungsbedingungen", documents.Html(LegalDocumentKind.TermsOfUse, new CultureInfo("de-DE")));
        Assert.Contains("Terms of use", documents.Html(LegalDocumentKind.TermsOfUse, new CultureInfo("en")));
    }

    [Fact]
    public void Only_terms_require_confirmation()
    {
        using var sp = _files.Build(new() { ["Legal:LegalNotice:Url"] = "https://example.org/imprint" });
        Assert.False(sp.GetRequiredService<LegalDocuments>().RequiresConfirmation);
    }
}
