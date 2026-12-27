namespace Slotter.Configuration;

/// <summary>Instance-wide settings, bound from the "App" configuration section.</summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>
    /// Public URL of this Slotter instance (e.g. <c>https://slotter.example.org/</c>). Absolute links that leave the
    /// request, such as links in emails, use it instead of the request's Host header. Required when email is enabled.
    /// </summary>
    public string PublicUrl { get; set; } = "";

    /// <summary>Name of this instance, shown in the app bar and the browser tab title.</summary>
    public string Name { get; set; } = "Slotter";

    /// <summary>Whether the page header shows <see cref="Name"/> next to the logo; off for logos that contain the name.</summary>
    public bool ShowNameInHeader { get; set; } = true;

    /// <summary>ISO 4217 code of the one currency all prices are in (e.g. <c>EUR</c>, <c>CHF</c>). No conversion.</summary>
    public string Currency { get; set; } = "EUR";

    /// <summary>Image file (PNG, JPEG, WebP, SVG) shown in the page header instead of the Slotter logo. Relative to the content root.</summary>
    public string Logo { get; set; } = "";

    /// <summary>Image file (PNG, ICO, SVG) used as browser tab icon instead of the Slotter icon. Relative to the content root.</summary>
    public string Favicon { get; set; } = "";

    /// <summary>
    /// Language of the values staff enter in translatable fields (resource names, event details …); one of the supported UI languages.
    /// Other languages are stored as translations (see <see cref="Localization.ITranslatable"/>).
    /// </summary>
    public string ContentLanguage { get; set; } = Localization.LocalizationExtensions.DefaultCulture;

    /// <summary>Accent colour <c>#RRGGBB</c> replacing Slotter's blue; contrast to white at least 4.5:1. Empty: Slotter's blue.</summary>
    public string PrimaryColor { get; set; } = "";

    /// <summary>The public URL with a trailing slash; throws if <see cref="PublicUrl"/> is not an absolute URL.</summary>
    public Uri PublicBaseUri() => new(PublicUrl.EndsWith('/') ? PublicUrl : PublicUrl + "/", UriKind.Absolute);

    /// <summary>
    /// Absolute link to <paramref name="relative"/> (path and query) on <see cref="PublicUrl"/>, keeping its path base.
    /// Throws <see cref="InvalidOperationException"/> if no public URL is configured (allowed only while email is disabled).
    /// </summary>
    public string Link(string relative)
    {
        if (string.IsNullOrWhiteSpace(PublicUrl))
        {
            throw new InvalidOperationException("App:PublicUrl is not configured.");
        }

        return new Uri(PublicBaseUri(), relative.TrimStart('/')).AbsoluteUri;
    }
}
