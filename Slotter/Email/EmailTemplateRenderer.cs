using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Slotter.Branding;
using Slotter.Configuration;
using Slotter.Resources;

namespace Slotter.Email;

/// <summary>
/// Renders an email in the current UI culture from the customized template of its type (<see cref="IEmailTemplateSource"/>)
/// or the default from resx keys <c>Email_{Type}_Subject</c>, <c>_Body</c> and <c>_Action</c>. Placeholders such as
/// <c>{RecipientName}</c> are replaced with HTML-encoded values in the body and raw values in the subject; <c>{ProductName}</c>
/// and <c>{Logo}</c> come from the branding settings. The action link is appended as a link in the primary colour (HTML) and
/// as full URL (text); the plain-text part is derived from the rendered body.
/// </summary>
public sealed partial class EmailTemplateRenderer(
    IStringLocalizer<AppStrings> localizer,
    IEmailTemplateSource? templates = null,
    BrandingAssets? branding = null,
    IOptions<AppOptions>? app = null)
{
    /// <summary>Branding for emails; the logo URL is absolute on <c>App:PublicUrl</c>, which is required while email is enabled.</summary>
    public EmailBranding Branding => branding is null
        ? EmailBranding.Default
        : branding.ForEmail(app?.Value.PublicUrl is { Length: > 0 } ? app.Value.PublicBaseUri() : null);

    public EmailMessage Render(EmailRecipient to, string type, IReadOnlyDictionary<string, string> values, string actionUrl)
    {
        var custom = templates?.Find(type, EmailTemplateService.CultureKey(CultureInfo.CurrentUICulture));
        var template = custom is null
            ? EmailTemplateService.Default(localizer, type)
            : new EmailTemplateContent(custom.Subject, custom.BodyHtml, custom.ActionLabel, Customized: true);
        return Render(to, type, template, values, actionUrl, Branding);
    }

    /// <summary>Renders <paramref name="template"/> as given, e.g. for the preview of unsaved input.</summary>
    public static EmailMessage Render(EmailRecipient to, string type, EmailTemplateContent template,
        IReadOnlyDictionary<string, string> values, string actionUrl, EmailBranding? branding = null)
    {
        branding ??= EmailBranding.Default;
        // {Logo} becomes an image, which the sanitizer would remove: it is filled with a marker no value can contain and
        // replaced after sanitizing.
        var logoMarker = "logo" + Guid.NewGuid().ToString("N");
        var all = new Dictionary<string, string>(values)
        {
            [EmailPlaceholders.ProductName] = branding.Name,
            [EmailPlaceholders.Logo] = logoMarker,
        };
        var subject = EmailHtml.FillSubject(template.Subject, all).Replace(logoMarker, branding.Name, StringComparison.Ordinal);
        // Sanitized before filling, so no placeholder sits in a link target, and after, for templates restored from a backup.
        var body = EmailHtml.Sanitize(EmailHtml.FillHtml(EmailHtml.Sanitize(template.BodyHtml), all));
        var logo = $"<img src=\"{WebUtility.HtmlEncode(branding.LogoUrl)}\" alt=\"{WebUtility.HtmlEncode(branding.Name)}\" height=\"48\" style=\"display:block;height:48px;border:0;\">";

        var text = new StringBuilder(EmailHtml.ToText(body).Replace(logoMarker, branding.Name, StringComparison.Ordinal)).Append("\n\n");
        text.Append(template.ActionLabel).Append(": ").Append(actionUrl).Append('\n');

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html><body style=\"font-family:Arial,Helvetica,sans-serif;font-size:15px;line-height:1.5;color:#1f1f1f;\">");
        // In a link target (the sanitizer keeps only href) the marker becomes the encoded name; elsewhere it is text.
        var htmlBody = LinkTarget().Replace(body, m => m.Value.Replace(logoMarker, Uri.EscapeDataString(branding.Name), StringComparison.Ordinal));
        html.Append(htmlBody.Replace(logoMarker, logo, StringComparison.Ordinal));
        html.Append("<p><a href=\"").Append(WebUtility.HtmlEncode(actionUrl))
            .Append("\" style=\"display:inline-block;padding:10px 18px;background:").Append(branding.PrimaryColor).Append(";color:#ffffff;text-decoration:none;border-radius:4px;\">")
            .Append(WebUtility.HtmlEncode(template.ActionLabel)).Append("</a></p>");
        html.Append("<p style=\"color:#666666;font-size:13px;word-break:break-all;\">").Append(WebUtility.HtmlEncode(actionUrl)).Append("</p>");
        html.Append("</body></html>");

        return new EmailMessage(to, type, subject, html.ToString(), text.ToString());
    }

    [GeneratedRegex("href=\"[^\"]*\"")]
    private static partial Regex LinkTarget();
}
