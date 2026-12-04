using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;
using Slotter.Resources;

namespace Slotter.Email;

/// <summary>
/// Renders an email from resx keys <c>Email_{Type}_Subject</c>, <c>_Body</c> and <c>_Action</c> in the current UI culture.
/// The body has paragraphs separated by blank lines and named placeholders such as <c>{UserName}</c>.
/// Values are HTML-encoded in the HTML part; the action link is appended as a link (HTML) and as full URL (text).
/// </summary>
public sealed partial class EmailTemplateRenderer(IStringLocalizer<AppStrings> localizer)
{
    public const string ProductName = "Slotter";

    public EmailMessage Render(EmailRecipient to, string type, IReadOnlyDictionary<string, string> values, string actionUrl)
    {
        var all = new Dictionary<string, string>(values) { ["ProductName"] = ProductName };
        var subject = Fill(localizer[$"Email_{type}_Subject"], all, encode: false);
        var paragraphs = localizer[$"Email_{type}_Body"].Value
            .ReplaceLineEndings("\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var action = localizer[$"Email_{type}_Action"].Value;

        var text = new StringBuilder();
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html><body style=\"font-family:Arial,Helvetica,sans-serif;font-size:15px;line-height:1.5;color:#1f1f1f;\">");
        foreach (var paragraph in paragraphs)
        {
            text.Append(Fill(paragraph, all, encode: false)).Append("\n\n");
            html.Append("<p>").Append(Fill(paragraph, all, encode: true).Replace("\n", "<br>")).Append("</p>");
        }

        text.Append(action).Append(": ").Append(actionUrl).Append('\n');
        html.Append("<p><a href=\"").Append(WebUtility.HtmlEncode(actionUrl))
            .Append("\" style=\"display:inline-block;padding:10px 18px;background:#1565c0;color:#ffffff;text-decoration:none;border-radius:4px;\">")
            .Append(WebUtility.HtmlEncode(action)).Append("</a></p>");
        html.Append("<p style=\"color:#666666;font-size:13px;word-break:break-all;\">").Append(WebUtility.HtmlEncode(actionUrl)).Append("</p>");
        html.Append("</body></html>");

        return new EmailMessage(to, type, subject, html.ToString(), text.ToString());
    }

    private static string Fill(string template, IReadOnlyDictionary<string, string> values, bool encode)
    {
        var source = encode ? WebUtility.HtmlEncode(template) : template;
        return Placeholder().Replace(source, m =>
            values.TryGetValue(m.Groups[1].Value, out var v) ? (encode ? WebUtility.HtmlEncode(v) : v) : m.Value);
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();
}
