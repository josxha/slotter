using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using Slotter.Resources;

namespace Slotter.Email;

/// <summary>
/// Renders an email in the current UI culture from the customized template of its type (<see cref="IEmailTemplateSource"/>)
/// or the default from resx keys <c>Email_{Type}_Subject</c>, <c>_Body</c> and <c>_Action</c>. Placeholders such as
/// <c>{RecipientName}</c> are replaced with HTML-encoded values in the body and raw values in the subject. The action link
/// is appended as a link (HTML) and as full URL (text); the plain-text part is derived from the rendered body.
/// </summary>
public sealed class EmailTemplateRenderer(IStringLocalizer<AppStrings> localizer, IEmailTemplateSource? templates = null)
{
    public const string ProductName = "Slotter";

    public EmailMessage Render(EmailRecipient to, string type, IReadOnlyDictionary<string, string> values, string actionUrl)
    {
        var custom = templates?.Find(type, EmailTemplateService.CultureKey(CultureInfo.CurrentUICulture));
        var template = custom is null
            ? EmailTemplateService.Default(localizer, type)
            : new EmailTemplateContent(custom.Subject, custom.BodyHtml, custom.ActionLabel, Customized: true);
        return Render(to, type, template, values, actionUrl);
    }

    /// <summary>Renders <paramref name="template"/> as given, e.g. for the preview of unsaved input.</summary>
    public static EmailMessage Render(EmailRecipient to, string type, EmailTemplateContent template,
        IReadOnlyDictionary<string, string> values, string actionUrl)
    {
        var all = new Dictionary<string, string>(values) { [EmailPlaceholders.ProductName] = ProductName };
        var subject = EmailHtml.FillSubject(template.Subject, all);
        // Sanitized before filling, so no placeholder sits in a link target, and after, for templates restored from a backup.
        var body = EmailHtml.Sanitize(EmailHtml.FillHtml(EmailHtml.Sanitize(template.BodyHtml), all));

        var text = new StringBuilder(EmailHtml.ToText(body)).Append("\n\n");
        text.Append(template.ActionLabel).Append(": ").Append(actionUrl).Append('\n');

        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html><body style=\"font-family:Arial,Helvetica,sans-serif;font-size:15px;line-height:1.5;color:#1f1f1f;\">");
        html.Append(body);
        html.Append("<p><a href=\"").Append(WebUtility.HtmlEncode(actionUrl))
            .Append("\" style=\"display:inline-block;padding:10px 18px;background:#1565c0;color:#ffffff;text-decoration:none;border-radius:4px;\">")
            .Append(WebUtility.HtmlEncode(template.ActionLabel)).Append("</a></p>");
        html.Append("<p style=\"color:#666666;font-size:13px;word-break:break-all;\">").Append(WebUtility.HtmlEncode(actionUrl)).Append("</p>");
        html.Append("</body></html>");

        return new EmailMessage(to, type, subject, html.ToString(), text.ToString());
    }
}
