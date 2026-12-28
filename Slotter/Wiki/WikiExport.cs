using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Slotter.Configuration;
using Slotter.Data;
using Slotter.Resources;

namespace Slotter.Wiki;

/// <summary>A downloaded file.</summary>
public sealed record WikiFile(string Name, string ContentType, byte[] Content);

/// <summary>
/// Markdown export of wiki pages: one file per page, or all pages the viewer may read as a ZIP file with an <c>index.md</c>. Links to wiki
/// pages point to the exported files where possible, else to the page on <c>App:PublicUrl</c> (a path if it is not configured).
/// </summary>
public sealed partial class WikiExport(
    IDbContextFactory<ApplicationDbContext> dbFactory, WikiService wiki, IOptions<AppOptions> app, IStringLocalizer<AppStrings> l)
{
    private const string MarkdownType = "text/markdown; charset=utf-8";

    /// <summary>The page at <paramref name="address"/> as Markdown; null if the viewer may not read it or it does not exist.</summary>
    public async Task<WikiFile?> PageAsync(ClaimsPrincipal viewer, string address, CancellationToken ct = default)
    {
        var (state, view) = await wiki.GetViewAsync(viewer, address, ct);
        if (state != WikiPageState.Found)
        {
            return null;
        }

        var markdown = ToMarkdown(view!.Page.Title, view.Page.Content, _ => null);
        return new WikiFile(FileName(address), MarkdownType, Encoding.UTF8.GetBytes(markdown));
    }

    /// <summary>All pages the viewer may read as ZIP file, flat, with <c>index.md</c> listing them as tree.</summary>
    public async Task<WikiFile> AllAsync(ClaimsPrincipal viewer, CancellationToken ct = default)
    {
        var tree = await wiki.GetTreeAsync(viewer, ct);
        // Overview nodes of resources (id 0) are listed in the index but have no file.
        var resources = (await wiki.GetResourceTreesAsync(viewer, ct)).Where(n => n.Children.Count > 0).ToList();
        var ids = Flatten(tree.Concat(resources)).Select(n => n.Page.Id).Where(id => id > 0).ToHashSet();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var pages = await db.WikiPages.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(ct);
        var exported = pages.Select(p => p.Address).ToHashSet(StringComparer.Ordinal);
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            await WriteAsync(zip, "index.md", Index(tree, resources), ct);
            foreach (var page in pages.OrderBy(p => p.Address, StringComparer.Ordinal))
            {
                var markdown = ToMarkdown(page.Title, page.Content, a => exported.Contains(a) ? FileName(a) : null);
                await WriteAsync(zip, FileName(page.Address), markdown, ct);
            }
        }

        return new WikiFile("wiki.zip", "application/zip", buffer.ToArray());
    }

    public static string FileName(string address) => address + ".md";

    /// <summary>
    /// Markdown of a page: the title as top-level heading, then the content. <paramref name="exportedFile"/> returns the file name of an
    /// exported page by address, or null to link the page on the instance.
    /// </summary>
    public string ToMarkdown(string title, string html, Func<string, string?> exportedFile)
    {
        var document = new HtmlParser().ParseDocument($"<body>{WikiHtml.Sanitize(html)}</body>");
        foreach (var link in document.Body!.QuerySelectorAll("a[href]"))
        {
            var href = link.GetAttribute("href")!;
            if (WikiHtml.IsLocalPath(href))
            {
                link.SetAttribute("href", WikiPath().Match(href) is { Success: true } m && exportedFile(m.Groups[1].Value) is { } file
                    ? file + m.Groups[2].Value
                    : Absolute(href));
            }
        }

        // Markdown has no underline: keep the text.
        foreach (var underline in document.Body.QuerySelectorAll("u").ToList())
        {
            underline.Replace([.. underline.ChildNodes]);
        }

        var config = new ReverseMarkdown.Config { GithubFlavored = true };
        config.Tags.Unknown = ReverseMarkdown.Config.UnknownTagsOption.Bypass;
        config.Formatting.RemoveComments = true;
        config.Links.SmartHref = true;
        var converter = new ReverseMarkdown.Converter(config);
        var body = converter.Convert(document.Body.InnerHtml).Trim();
        return $"# {EscapeHeading(title)}\n\n{body}\n";
    }

    private string Absolute(string path) =>
        string.IsNullOrWhiteSpace(app.Value.PublicUrl) ? path : app.Value.Link(path);

    /// <summary>The pages as nested list; <paramref name="resources"/> follow under "Resources", each resource name with its pages.</summary>
    private string Index(IReadOnlyList<WikiTreeNode> tree, IReadOnlyList<WikiTreeNode> resources)
    {
        var text = new StringBuilder("# Wiki\n\n");
        void Append(IReadOnlyList<WikiTreeNode> nodes, int depth)
        {
            foreach (var node in nodes)
            {
                text.Append(' ', depth * 2).Append("- ");
                if (node.Page.Id > 0)
                {
                    text.Append('[').Append(EscapeLinkText(node.Page.Title)).Append("](").Append(FileName(node.Page.Address)).Append(')');
                }
                else
                {
                    text.Append(EscapeHeading(node.Page.Title));
                }

                text.Append('\n');
                Append(node.Children, depth + 1);
            }
        }

        Append(tree, 0);
        if (resources.Count > 0)
        {
            text.Append("\n## ").Append(l["Wiki_Resources"]).Append("\n\n");
            Append(resources, 0);
        }

        return text.ToString();
    }

    private static IEnumerable<WikiTreeNode> Flatten(IEnumerable<WikiTreeNode> nodes) =>
        nodes.SelectMany(n => new[] { n }.Concat(Flatten(n.Children)));

    private static async Task WriteAsync(ZipArchive zip, string name, string text, CancellationToken ct)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        await using var stream = await entry.OpenAsync(ct);
        await stream.WriteAsync(Encoding.UTF8.GetBytes(text), ct);
    }

    /// <summary>The title as literal Markdown text: characters that start formatting, links or HTML are escaped.</summary>
    private static string EscapeHeading(string title) => MarkdownSpecial().Replace(title.Replace("\n", " ", StringComparison.Ordinal), @"\$0");

    [GeneratedRegex(@"[\\`*_\[\]<>#|~&]")]
    private static partial Regex MarkdownSpecial();

    private static string EscapeLinkText(string title) =>
        title.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("[", "\\[", StringComparison.Ordinal).Replace("]", "\\]", StringComparison.Ordinal);

    /// <summary><c>/wiki/{address}</c> with an optional fragment or query.</summary>
    [GeneratedRegex(@"^/wiki/([a-z0-9]+(?:-[a-z0-9]+)*)/?([#?].*)?$")]
    private static partial Regex WikiPath();
}
