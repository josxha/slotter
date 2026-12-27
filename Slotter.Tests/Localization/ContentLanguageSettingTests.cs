using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Configuration;
using Slotter.Tests.Legal;

namespace Slotter.Tests.Localization;

/// <summary>Validation of App:ContentLanguage (content-translations, "Content language").</summary>
public sealed class ContentLanguageSettingTests : IDisposable
{
    private readonly LegalTestFiles _files = new();

    public void Dispose() => _files.Dispose();

    [Fact]
    public void Default_is_English()
    {
        using var sp = _files.Build([]);

        Assert.Equal("en", sp.GetRequiredService<IOptions<AppOptions>>().Value.ContentLanguage);
    }

    [Fact]
    public void German_is_accepted()
    {
        using var sp = _files.Build(new() { ["App:ContentLanguage"] = "de" });

        Assert.Equal("de", sp.GetRequiredService<IOptions<AppOptions>>().Value.ContentLanguage);
    }

    [Fact]
    public void Unsupported_language_fails_naming_the_setting()
    {
        using var sp = _files.Build(new() { ["App:ContentLanguage"] = "fr" });

        var e = Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<AppOptions>>().Value);
        Assert.Contains("App:ContentLanguage", e.Message);
    }
}
