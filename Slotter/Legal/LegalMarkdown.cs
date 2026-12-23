using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Slotter.Legal;

/// <summary>
/// Renders legal documents from Markdown. HTML in the source is escaped, images are replaced by their text (no external
/// resources), and links keep only http, https, mailto and relative targets; other links become plain text. See decision 051.
/// </summary>
public static partial class LegalMarkdown
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseAutoLinks()
        .DisableHtml()
        .Build();

    public static string ToHtml(string markdown)
    {
        var document = Markdown.Parse(markdown, Pipeline);
        foreach (var link in document.Descendants<LinkInline>().ToList())
        {
            if (link.IsImage || !IsSafe(link.Url))
            {
                Unwrap(link);
            }
        }

        foreach (var autolink in document.Descendants<AutolinkInline>().ToList())
        {
            if (!autolink.IsEmail && !IsSafe(autolink.Url))
            {
                autolink.ReplaceBy(new LiteralInline(autolink.Url));
            }
        }

        return document.ToHtml(Pipeline);
    }

    /// <summary>Relative targets (paths, fragments) and http, https and mailto URLs.</summary>
    internal static bool IsSafe(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        // Browsers drop control characters, tabs and newlines before reading the scheme ("java\tscript:").
        var scheme = SchemePattern().Match(new string(url.Where(c => c > ' ').ToArray()));
        return !scheme.Success || scheme.Groups[1].Value.ToLowerInvariant() is "http" or "https" or "mailto";
    }

    /// <summary>A leading URI scheme (RFC 3986).</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"^([a-zA-Z][a-zA-Z0-9+.\-]*):")]
    private static partial System.Text.RegularExpressions.Regex SchemePattern();

    /// <summary>Replaces the link by its children, so its text stays without a target.</summary>
    private static void Unwrap(LinkInline link)
    {
        if (link.FirstChild is null)
        {
            link.ReplaceBy(new LiteralInline(link.Title ?? ""));
            return;
        }

        var children = new List<Inline>();
        for (var child = link.FirstChild; child is not null; child = child.NextSibling)
        {
            children.Add(child);
        }

        Inline anchor = link;
        foreach (var child in children)
        {
            child.Remove();
            anchor.InsertAfter(child);
            anchor = child;
        }

        link.Remove();
    }
}
