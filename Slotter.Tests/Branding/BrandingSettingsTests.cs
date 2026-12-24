using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Branding;
using Slotter.Configuration;
using Slotter.Tests.Legal;

namespace Slotter.Tests.Branding;

/// <summary>Validation of App:Logo, App:Favicon and App:PrimaryColor and the values of <see cref="BrandingAssets"/> (app-layout).</summary>
public sealed class BrandingSettingsTests : IDisposable
{
    private readonly LegalTestFiles _files = new();

    public void Dispose() => _files.Dispose();

    private string File(string name, int size = 16)
    {
        System.IO.File.WriteAllBytes(Path.Combine(_files.Root, name), new byte[size]);
        return name;
    }

    private string Fail(Dictionary<string, string?> values)
    {
        using var sp = _files.Build(values);
        return Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<IOptions<AppOptions>>().Value).Message;
    }

    [Fact]
    public void Nothing_set_keeps_the_Slotter_defaults()
    {
        using var sp = _files.Build([]);
        var branding = sp.GetRequiredService<BrandingAssets>();

        Assert.Null(branding.Logo);
        Assert.Null(branding.Favicon);
        Assert.Equal("images/logo.png", branding.LogoPath);
        Assert.Equal("favicon.png", branding.FaviconPath);
        Assert.Equal("#1C6DD0", branding.PrimaryColor);
        Assert.Equal("#1C6DD0", branding.Theme.PaletteLight.Primary.ToString(MudBlazor.Utilities.MudColorOutputFormats.Hex).ToUpperInvariant());
    }

    [Fact]
    public void Configured_files_and_colour_are_used()
    {
        using var sp = _files.Build(new()
        {
            ["App:Logo"] = File("logo.svg"), ["App:Favicon"] = File("icon.ico"), ["App:PrimaryColor"] = "#7b1fa2",
        });
        var branding = sp.GetRequiredService<BrandingAssets>();

        Assert.Equal("image/svg+xml", branding.Logo!.ContentType);
        Assert.Equal("image/x-icon", branding.Favicon!.ContentType);
        Assert.Matches("^branding/logo\\?v=[0-9a-f]{8}$", branding.LogoPath);
        Assert.Matches("^branding/favicon\\?v=[0-9a-f]{8}$", branding.FaviconPath);
        Assert.Equal("#7B1FA2", branding.PrimaryColor);
        Assert.Equal("#7B1FA2", branding.Theme.PaletteLight.Primary.ToString(MudBlazor.Utilities.MudColorOutputFormats.Hex).ToUpperInvariant());
        Assert.Equal("#52606D", branding.Theme.PaletteLight.Secondary.ToString(MudBlazor.Utilities.MudColorOutputFormats.Hex).ToUpperInvariant());
    }

    [Fact]
    public void The_version_changes_with_the_content()
    {
        string Version(int size)
        {
            File("logo.png", size);
            using var sp = _files.Build(new() { ["App:Logo"] = "logo.png" });
            return sp.GetRequiredService<BrandingAssets>().Logo!.Version;
        }

        Assert.NotEqual(Version(10), Version(11));
    }

    [Fact]
    public void Email_branding_has_an_absolute_logo_url()
    {
        using var sp = _files.Build(new() { ["App:Name"] = "Lab booking", ["App:Logo"] = File("logo.png") });
        var email = sp.GetRequiredService<BrandingAssets>().ForEmail(new Uri("https://slotter.example.org/app/"));

        Assert.Equal("Lab booking", email.Name);
        Assert.StartsWith("https://slotter.example.org/app/branding/logo?v=", email.LogoUrl);
    }

    [Fact]
    public void Email_branding_without_public_url_has_a_relative_logo_url()
    {
        using var sp = _files.Build([]);
        Assert.Equal("images/logo.png", sp.GetRequiredService<BrandingAssets>().ForEmail(null).LogoUrl);
    }

    [Fact]
    public void A_folder_instead_of_a_file_fails()
    {
        Directory.CreateDirectory(Path.Combine(_files.Root, "logo.png"));
        Assert.Contains("App:Logo cannot be read", Fail(new() { ["App:Logo"] = "logo.png" }));
    }

    [Fact]
    public void Missing_logo_file_fails() => Assert.Contains("App:Logo", Fail(new() { ["App:Logo"] = "missing.png" }));

    [Fact]
    public void Unsupported_icon_type_fails() => Assert.Contains("App:Favicon", Fail(new() { ["App:Favicon"] = File("icon.gif") }));

    [Fact]
    public void Ico_is_no_logo_type() => Assert.Contains("App:Logo", Fail(new() { ["App:Logo"] = File("logo.ico") }));

    [Fact]
    public void Files_over_1_MB_fail() =>
        Assert.Contains("App:Logo", Fail(new() { ["App:Logo"] = File("logo.png", (int)BrandingAssets.MaxFileSize + 1) }));

    [Theory]
    [InlineData("purple")]
    [InlineData("#7B1FA")]
    [InlineData("7B1FA2")]
    [InlineData("#7B1FAG")]
    public void Colour_must_be_hex(string value) => Assert.Contains("App:PrimaryColor", Fail(new() { ["App:PrimaryColor"] = value }));

    [Fact]
    public void Colour_with_low_contrast_fails_with_the_ratio()
    {
        var message = Fail(new() { ["App:PrimaryColor"] = "#FFD54F" });

        Assert.Contains("App:PrimaryColor", message);
        Assert.Contains("1.4:1", message);
    }

    [Theory]
    [InlineData("#000000", 21.0)]
    [InlineData("#FFFFFF", 1.0)]
    [InlineData("#1C6DD0", 5.1)]
    [InlineData("#7B1FA2", 8.2)]
    public void Contrast_to_white(string color, double expected) => Assert.Equal(expected, BrandingColor.ContrastToWhite(color), 1);
}
