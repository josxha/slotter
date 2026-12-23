using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace Slotter.Email;

/// <summary>HTML of email template bodies: sanitizing, placeholders, conversion of plain-text defaults and the plain-text part.</summary>
public static partial class EmailHtml
{
    private static readonly string[] AllowedTags = ["p", "div", "br", "h1", "h2", "h3", "strong", "b", "em", "i", "u", "s", "strike", "ul", "ol", "li", "blockquote", "a"];
    private static readonly string[] BlockTags = ["P", "DIV", "H1", "H2", "H3", "BLOCKQUOTE", "UL", "OL"];

    private static readonly string[] DroppedWithContent = ["SCRIPT", "STYLE", "TEMPLATE", "NOSCRIPT", "IFRAME", "OBJECT", "TITLE", "HEAD", "SVG", "MATH"];

    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    private static HtmlSanitizer CreateSanitizer()
    {
        var options = new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(AllowedTags, StringComparer.OrdinalIgnoreCase),
            AllowedAttributes = new HashSet<string>(["href"], StringComparer.OrdinalIgnoreCase),
            AllowedSchemes = new HashSet<string>(["http", "https", "mailto"], StringComparer.OrdinalIgnoreCase),
            UriAttributes = new HashSet<string>(["href"], StringComparer.OrdinalIgnoreCase),
        };
        var sanitizer = new HtmlSanitizer(options) { KeepChildNodes = true };
        // Text of removed tags is kept, except for elements whose content is code or metadata.
        sanitizer.RemovingTag += (_, e) =>
        {
            if (DroppedWithContent.Contains(e.Tag.TagName))
            {
                e.Tag.TextContent = "";
            }
        };
        // Links whose target was removed keep their text only.
        sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is IElement { TagName: "A" } a && !a.HasAttribute("href"))
            {
                a.Replace([.. a.ChildNodes]);
            }
        };
        return sanitizer;
    }

    /// <summary>Removes every tag, attribute and link target the template body does not support; keeps their text.</summary>
    public static string Sanitize(string html) => Sanitizer.Sanitize(html ?? "").Trim();

    /// <summary>Plain-text default (paragraphs separated by blank lines) as HTML paragraphs.</summary>
    public static string FromText(string text) =>
        string.Concat(text.ReplaceLineEndings("\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => $"<p>{WebUtility.HtmlEncode(p).Replace("\n", "<br>", StringComparison.Ordinal)}</p>"));

    /// <summary>Placeholder names used in <paramref name="template"/>, in order of appearance.</summary>
    public static IEnumerable<string> PlaceholdersIn(string template) =>
        Placeholder().Matches(WebUtility.HtmlDecode(template ?? "")).Select(m => m.Groups[1].Value).Distinct();

    /// <summary>Replaces known placeholders in HTML with encoded values (line breaks as <c>&lt;br&gt;</c>); unknown ones stay.</summary>
    public static string FillHtml(string html, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(html, m => values.TryGetValue(m.Groups[1].Value, out var v)
            ? WebUtility.HtmlEncode(v).ReplaceLineEndings("\n").Replace("\n", "<br>", StringComparison.Ordinal)
            : m.Value);

    /// <summary>Replaces known placeholders in plain text with the raw values; unknown ones stay.</summary>
    public static string FillText(string text, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(text, m => values.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

    /// <summary>Plain text of a body: blocks separated by blank lines, list items as lines, links followed by their URL.</summary>
    public static string ToText(string html)
    {
        var document = new HtmlParser().ParseDocument($"<body>{html}</body>");
        var text = new StringBuilder();
        Append(document.Body!, text);
        return MultipleBlankLines().Replace(text.ToString().Replace("\r", "", StringComparison.Ordinal), "\n\n").Trim('\n', ' ');
    }

    private static void Append(INode node, StringBuilder text)
    {
        foreach (var child in node.ChildNodes)
        {
            switch (child)
            {
                case IText t:
                    text.Append(WhiteSpace().Replace(t.Data, " "));
                    break;
                case IElement { TagName: "BR" }:
                    text.Append('\n');
                    break;
                case IElement { TagName: "LI" } li:
                    var number = li.ParentElement is { TagName: "OL" } ol ? $"{ol.Children.Index(li) + 1}. " : "- ";
                    text.Append('\n').Append(number);
                    Append(li, text);
                    break;
                case IElement { TagName: "A" } a:
                    var start = text.Length;
                    Append(a, text);
                    var label = text.ToString(start, text.Length - start).Trim();
                    var href = a.GetAttribute("href");
                    if (!string.IsNullOrEmpty(href) && label != href)
                    {
                        text.Append(" (").Append(href).Append(')');
                    }

                    break;
                case IElement e when BlockTags.Contains(e.TagName):
                    text.Append("\n\n");
                    Append(e, text);
                    text.Append("\n\n");
                    break;
                default:
                    Append(child, text);
                    break;
            }
        }
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"[ \t]*\n[ \t]*\n(\s*\n)*")]
    private static partial Regex MultipleBlankLines();

    [GeneratedRegex(@"[ \t\r\n]+")]
    private static partial Regex WhiteSpace();
}
