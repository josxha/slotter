using System.IO.Compression;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Configuration;
using Slotter.Tests.Bookings;
using Slotter.Wiki;

namespace Slotter.Tests.Wiki;

public sealed class WikiExportTests : BookingTestBase
{
    private static readonly ClaimsPrincipal Visitor = new(new ClaimsIdentity());

    private readonly WikiService _service;
    private readonly WikiExport _export;

    public WikiExportTests()
    {
        _service = Scope.ServiceProvider.GetRequiredService<WikiService>();
        _export = Scope.ServiceProvider.GetRequiredService<WikiExport>();
    }

    private async Task CreateAsync(string title, string content, WikiAudience audience = WikiAudience.Public, string[]? roles = null)
    {
        var result = await _service.SaveAsync(Admin, new WikiPage
        {
            Title = title, Content = content, Audience = audience, Roles = (roles ?? []).Select(r => new WikiPageRole { RoleId = r }).ToList(),
        });
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Code)));
    }

    private static WikiExport Exporter(string publicUrl) =>
        new(null!, null!, Options.Create(new AppOptions { PublicUrl = publicUrl }), null!);

    [Fact]
    public void Markdown_keeps_formatting_and_drops_underline()
    {
        var markdown = Exporter("").ToMarkdown("Laser cutter",
            "<h2>Rules</h2><p><strong>Wear goggles</strong>, <u>always</u>, <s>never</s></p><ul><li>One</li></ul>" +
            "<table><thead><tr><th>Step</th><th>Check</th></tr></thead><tbody><tr><td>1</td><td>Lid</td></tr></tbody></table>", _ => null);

        Assert.StartsWith("# Laser cutter\n\n", markdown);
        Assert.Contains("## Rules", markdown);
        Assert.Contains("**Wear goggles**, always, ~~never~~", markdown);
        Assert.Contains("- One", markdown);
        Assert.Contains("| Step | Check |", markdown);
    }

    [Fact]
    public void Wiki_links_point_to_files_or_the_instance()
    {
        var html = "<p><a href=\"/wiki/laser-cutter#rules\">Laser</a> <a href=\"/wiki/staff\">Staff</a> <a href=\"/book\">Book</a></p>";
        var markdown = Exporter("https://lab.example.org").ToMarkdown("T", html, a => a == "laser-cutter" ? "laser-cutter.md" : null);

        Assert.Contains("[Laser](laser-cutter.md#rules)", markdown);
        Assert.Contains("[Staff](https://lab.example.org/wiki/staff)", markdown);
        Assert.Contains("[Book](https://lab.example.org/book)", markdown);
        Assert.Contains("[Staff](/wiki/staff)", Exporter("").ToMarkdown("T", html, _ => null));
    }

    [Fact]
    public void Heading_characters_in_the_title_are_escaped() =>
        Assert.StartsWith("# C\\# basics \\<b\\> \\*new\\* \\_draft\\_\n", Exporter("").ToMarkdown("C# basics <b> *new* _draft_", "", _ => null));

    [Fact]
    public void Escaped_markup_in_the_text_stays_text()
    {
        var markdown = Exporter("").ToMarkdown("T", "<p>Use &lt;b&gt; for bold, 2 * 3 and snake_case</p>", _ => null);

        Assert.DoesNotContain("<b>", markdown);
        Assert.Contains("b", markdown);
    }

    [Fact]
    public async Task Page_export_needs_read_access()
    {
        await InitAsync();
        await CreateAsync("Laser cutter", "<p><strong>Wear goggles</strong></p>");
        await CreateAsync("Staff area", "<p>Secret</p>", WikiAudience.Roles, [StaffRole]);

        var file = await _export.PageAsync(P(Jdoe), "laser-cutter");
        Assert.Equal("laser-cutter.md", file!.Name);
        var markdown = Encoding.UTF8.GetString(file.Content);
        Assert.StartsWith("# Laser cutter", markdown);
        Assert.Contains("**Wear goggles**", markdown);
        Assert.Null(await _export.PageAsync(P(Jdoe), "staff-area"));
        Assert.Null(await _export.PageAsync(Visitor, "unknown"));
    }

    [Fact]
    public async Task Wiki_export_contains_readable_pages_and_an_index()
    {
        await InitAsync();
        await CreateAsync("Machines", "<p>See <a href=\"/wiki/laser-cutter\">Laser cutter</a> and <a href=\"/wiki/staff-area\">staff</a></p>");
        await CreateAsync("Laser cutter", "<p>Wear goggles</p>");
        await CreateAsync("Staff area", "<p>Secret</p>", WikiAudience.Roles, [StaffRole]);

        var file = await _export.AllAsync(P(Jdoe));
        Assert.Equal(("wiki.zip", "application/zip"), (file.Name, file.ContentType));
        using var zip = new ZipArchive(new MemoryStream(file.Content));
        Assert.Equal(["index.md", "laser-cutter.md", "machines.md"], zip.Entries.Select(e => e.FullName).Order());
        string Read(string name)
        {
            using var reader = new StreamReader(zip.GetEntry(name)!.Open());
            return reader.ReadToEnd();
        }

        Assert.Contains("[Laser cutter](laser-cutter.md)", Read("machines.md"));
        Assert.Contains("](https://slotter.example.org/wiki/staff-area)", Read("machines.md"));
        Assert.Contains("- [Machines](machines.md)", Read("index.md"));
    }

    [Fact]
    public async Task Resource_pages_are_listed_below_their_resource()
    {
        await InitAsync();
        var laser = await CreateResourceAsync("Laser cutter");
        await CreateResourceAsync("Drill");
        Assert.True((await _service.SaveAsync(Admin, new WikiPage { Title = "Laser cutter safety", Audience = WikiAudience.Public, ResourceId = laser })).Succeeded);

        using var zip = new ZipArchive(new MemoryStream((await _export.AllAsync(P(Jdoe))).Content));
        using var reader = new StreamReader(zip.GetEntry("index.md")!.Open());

        Assert.Equal(["index.md", "laser-cutter-safety.md"], zip.Entries.Select(e => e.FullName).Order());
        Assert.Equal("# Wiki\n\n\n## Resources\n\n- Laser cutter\n  - [Laser cutter safety](laser-cutter-safety.md)\n", reader.ReadToEnd());
    }

    [Fact]
    public async Task Page_titled_index_does_not_replace_the_index_file()
    {
        await InitAsync();
        await CreateAsync("Index", "<p>Overview</p>");

        var file = await _export.AllAsync(P(Jdoe));
        using var zip = new ZipArchive(new MemoryStream(file.Content));
        Assert.Equal(["index-page.md", "index.md"], zip.Entries.Select(e => e.FullName).Order());
    }
}
