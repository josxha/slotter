using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Ganss.Xss;

namespace Slotter.Wiki;

/// <summary>HTML of wiki pages: sanitizing and the plain text for the search.</summary>
public static partial class WikiHtml
{
    private static readonly string[] AllowedTags =
    [
        "p", "div", "br", "h1", "h2", "h3", "h4", "h5", "h6", "strong", "b", "em", "i", "u", "s", "strike", "ul", "ol", "li", "blockquote", "a",
        "table", "thead", "tbody", "tfoot", "tr", "th", "td",
    ];

    private static readonly string[] DroppedWithContent = ["SCRIPT", "STYLE", "TEMPLATE", "NOSCRIPT", "IFRAME", "OBJECT", "TITLE", "HEAD", "SVG", "MATH"];

    private static readonly HashSet<string> AllowedSchemes = new(["http", "https", "mailto"], StringComparer.OrdinalIgnoreCase);

    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    private static HtmlSanitizer CreateSanitizer()
    {
        var options = new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(AllowedTags, StringComparer.OrdinalIgnoreCase),
            AllowedAttributes = new HashSet<string>(["href", "target", "colspan", "rowspan"], StringComparer.OrdinalIgnoreCase),
            AllowedSchemes = AllowedSchemes,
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
        sanitizer.PostProcessNode += (_, e) =>
        {
            if (e.Node is not IElement element)
            {
                return;
            }

            if (element.TagName == "A" && !IsAllowedTarget(element.GetAttribute("href")))
            {
                element.Replace([.. element.ChildNodes]);
                return;
            }

            if (element.TagName == "A" && element.GetAttribute("target") == "_blank")
            {
                // "Open in new window" of the link tool; the new page gets no access to this one.
                element.SetAttribute("rel", "noopener noreferrer");
            }
            else
            {
                element.RemoveAttribute("target");
            }

            if (element.TagName is not ("TD" or "TH"))
            {
                element.RemoveAttribute("colspan");
                element.RemoveAttribute("rowspan");
            }
        };
        return sanitizer;
    }

    /// <summary>
    /// Absolute <c>http</c>, <c>https</c> or <c>mailto</c> URLs, and paths on this instance starting with exactly one <c>/</c>
    /// (<c>//host</c> and <c>/\host</c> would leave the instance).
    /// </summary>
    public static bool IsAllowedTarget(string? href)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return false;
        }

        if (IsLocalPath(href))
        {
            return true;
        }

        return Uri.TryCreate(href, UriKind.Absolute, out var uri) && AllowedSchemes.Contains(uri.Scheme) && !href.Contains('\\');
    }

    /// <summary>Whether <paramref name="href"/> is a path on this instance.</summary>
    public static bool IsLocalPath(string href) =>
        href.Length > 0 && href[0] == '/' && (href.Length == 1 || href[1] is not ('/' or '\\')) && !href.Contains('\\')
        && !href.Any(char.IsControl);

    /// <summary>Removes every tag, attribute and link target a page does not support; keeps their text.</summary>
    public static string Sanitize(string? html) => Sanitizer.Sanitize(html ?? "").Trim();

    /// <summary>
    /// Sanitized content for the page view: paths on this instance (<c>/wiki/x</c>) become relative to the document base
    /// (<c>wiki/x</c>), so they stay in the app when it runs under a path base.
    /// </summary>
    public static string ForDisplay(string? html)
    {
        var sanitized = Sanitize(html);
        if (!sanitized.Contains("href=\"/", StringComparison.Ordinal))
        {
            return sanitized;
        }

        var document = new HtmlParser().ParseDocument($"<body>{sanitized}</body>");
        foreach (var link in document.Body!.QuerySelectorAll("a[href]"))
        {
            if (link.GetAttribute("href") is { } href && IsLocalPath(href))
            {
                link.SetAttribute("href", href.Length == 1 ? "./" : href[1..]);
            }
        }

        return document.Body.InnerHtml;
    }

    private static readonly HashSet<string> InlineTags = new(["STRONG", "B", "EM", "I", "U", "S", "STRIKE", "A"], StringComparer.Ordinal);

    /// <summary>Text of the content without markup; blocks, cells and line breaks are separated by one space.</summary>
    public static string ToPlainText(string html)
    {
        var document = new HtmlParser().ParseDocument($"<body>{html}</body>");
        var text = new StringBuilder();
        Append(document.Body!, text);
        return WhiteSpace().Replace(text.ToString(), " ").Trim();
    }

    private static void Append(INode node, StringBuilder text)
    {
        foreach (var child in node.ChildNodes)
        {
            switch (child)
            {
                case IText t:
                    text.Append(t.Data);
                    break;
                case IElement e when InlineTags.Contains(e.TagName):
                    Append(e, text);
                    break;
                default:
                    text.Append(' ');
                    Append(child, text);
                    text.Append(' ');
                    break;
            }
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
