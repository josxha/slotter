using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Slotter.Components.Layout;
using Slotter.Configuration;
using Slotter.Email;
using MudBlazor;

namespace Slotter.Branding;

/// <summary>A configured image read into memory at startup; <paramref name="Version"/> changes with the content.</summary>
public sealed record BrandingFile(byte[] Content, string ContentType, string Version);

/// <summary>
/// Instance name, logo, tab icon and primary colour from the "App" settings. Files are read once at startup (validated by
/// <see cref="AppOptionsValidator"/>) and served by <see cref="BrandingEndpoints"/>; without a setting the Slotter defaults apply.
/// </summary>
public sealed class BrandingAssets
{
    public const string DefaultLogoPath = "images/logo.png";
    public const string DefaultFaviconPath = "favicon.png";
    public const long MaxFileSize = 1024 * 1024;

    public static readonly IReadOnlyDictionary<string, string> LogoTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".webp"] = "image/webp", [".svg"] = "image/svg+xml",
    };

    public static readonly IReadOnlyDictionary<string, string> FaviconTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png", [".ico"] = "image/x-icon", [".svg"] = "image/svg+xml",
    };

    public BrandingAssets(IOptions<AppOptions> options, IServiceProvider services)
    {
        var app = options.Value;
        var environment = services.GetService<IHostEnvironment>();
        Name = app.Name;
        Logo = Read(environment, app.Logo, LogoTypes);
        Favicon = Read(environment, app.Favicon, FaviconTypes);
        PrimaryColor = app.PrimaryColor.Length > 0 ? app.PrimaryColor.ToUpperInvariant() : SlotterTheme.DefaultPrimary;
        Theme = SlotterTheme.Create(PrimaryColor);
    }

    public string Name { get; }

    public BrandingFile? Logo { get; }

    public BrandingFile? Favicon { get; }

    /// <summary>The configured primary colour, else Slotter's blue (<c>#RRGGBB</c>).</summary>
    public string PrimaryColor { get; }

    public MudTheme Theme { get; }

    /// <summary>Relative URL of the header logo: the configured file with its version, else the Slotter logo.</summary>
    public string LogoPath => Logo is null ? DefaultLogoPath : $"branding/logo?v={Logo.Version}";

    /// <summary>Relative URL of the tab icon: the configured file with its version, else the Slotter icon.</summary>
    public string FaviconPath => Favicon is null ? DefaultFaviconPath : $"branding/favicon?v={Favicon.Version}";

    /// <summary>Branding values for emails, with the logo as absolute URL on <paramref name="baseUri"/> (ends with a slash), else relative.</summary>
    public EmailBranding ForEmail(Uri? baseUri) => new(Name, PrimaryColor, baseUri is null ? LogoPath : new Uri(baseUri, LogoPath).AbsoluteUri);

    /// <summary>Content type of <paramref name="path"/> if its extension is in <paramref name="types"/>, else null.</summary>
    public static string? ContentType(string path, IReadOnlyDictionary<string, string> types) =>
        types.TryGetValue(Path.GetExtension(path), out var type) ? type : null;

    private static BrandingFile? Read(IHostEnvironment? environment, string path, IReadOnlyDictionary<string, string> types)
    {
        if (path.Length == 0)
        {
            return null;
        }

        var content = File.ReadAllBytes(ContentPaths.Resolve(environment, path));
        var version = Convert.ToHexStringLower(SHA256.HashData(content))[..8];
        return new BrandingFile(content, ContentType(path, types)!, version);
    }
}
