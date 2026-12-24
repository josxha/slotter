using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Legal;

namespace Slotter.Tests.Legal;

public sealed class LegalOptionsTests : IDisposable
{
    private readonly LegalTestFiles _files = new();

    public void Dispose() => _files.Dispose();

    private string Fail(Dictionary<string, string?> values)
    {
        using var sp = _files.Build(values);
        return Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<LegalOptions>>().Value).Message;
    }

    [Fact]
    public void Nothing_set_is_valid_and_has_no_documents()
    {
        using var sp = _files.Build([]);
        var documents = sp.GetRequiredService<LegalDocuments>();
        Assert.Empty(documents.Links);
        Assert.False(documents.RequiresConfirmation);
    }

    [Theory]
    [InlineData("Legal:LegalNotice:Url", "imprint.html")]
    [InlineData("Legal:PrivacyPolicy:Url", "ftp://example.org/privacy")]
    [InlineData("Legal:TermsOfUse:Url", "javascript:alert(1)")]
    public void Url_must_be_absolute_http(string key, string value) =>
        Assert.Contains(key, Fail(new() { [key] = value }));

    [Fact]
    public void Url_and_file_together_fail()
    {
        var file = _files.Write("terms.md", "# Terms");
        Assert.Contains("Legal:TermsOfUse", Fail(new() { ["Legal:TermsOfUse:Url"] = "https://example.org/terms", ["Legal:TermsOfUse:File"] = file }));
    }

    [Fact]
    public void Files_without_default_file_fail()
    {
        var file = _files.Write("datenschutz.md", "# Datenschutz");
        Assert.Contains("Legal:PrivacyPolicy:Files", Fail(new() { ["Legal:PrivacyPolicy:Files:de"] = file }));
    }

    [Fact]
    public void Missing_file_fails()
    {
        Assert.Contains("Legal:PrivacyPolicy:File", Fail(new() { ["Legal:PrivacyPolicy:File"] = "missing.md" }));
    }

    [Fact]
    public void Missing_language_file_fails()
    {
        var file = _files.Write("privacy.md", "# Privacy");
        Assert.Contains("Legal:PrivacyPolicy:Files:de", Fail(new() { ["Legal:PrivacyPolicy:File"] = file, ["Legal:PrivacyPolicy:Files:de"] = "missing.md" }));
    }

    [Fact]
    public void Unsupported_culture_fails()
    {
        var file = _files.Write("privacy.md", "# Privacy");
        Assert.Contains("Legal:PrivacyPolicy:Files:fr", Fail(new() { ["Legal:PrivacyPolicy:File"] = file, ["Legal:PrivacyPolicy:Files:fr"] = file }));
    }

    [Fact]
    public void Absolute_file_path_is_read()
    {
        var path = Path.Combine(_files.Root, _files.Write("privacy.md", "# Privacy"));
        using var sp = _files.Build(new() { ["Legal:PrivacyPolicy:File"] = path });
        Assert.True(sp.GetRequiredService<LegalDocuments>().HasPrivacyPolicy);
    }
}
