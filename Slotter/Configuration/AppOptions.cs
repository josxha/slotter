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

    /// <summary>ISO 4217 code of the one currency all prices are in (e.g. <c>EUR</c>, <c>CHF</c>). No conversion.</summary>
    public string Currency { get; set; } = "EUR";

    /// <summary>The public URL with a trailing slash; throws if <see cref="PublicUrl"/> is not an absolute URL.</summary>
    public Uri PublicBaseUri() => new(PublicUrl.EndsWith('/') ? PublicUrl : PublicUrl + "/", UriKind.Absolute);

    /// <summary>
    /// Absolute link to <paramref name="relative"/> (path and query) on <see cref="PublicUrl"/>. Without a public URL, which startup
    /// allows only while email is disabled, the root-relative path; such links are never sent.
    /// </summary>
    public string Link(string relative)
    {
        relative = relative.TrimStart('/');
        return string.IsNullOrWhiteSpace(PublicUrl) ? "/" + relative : new Uri(PublicBaseUri(), relative).AbsoluteUri;
    }
}
