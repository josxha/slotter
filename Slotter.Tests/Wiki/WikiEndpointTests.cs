using System.IO.Compression;
using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authorization;
using Slotter.Data;
using Slotter.Tests.Web;
using Slotter.Wiki;

namespace Slotter.Tests.Wiki;

/// <summary>Markdown and ZIP export endpoints through HTTP.</summary>
public sealed class WikiEndpointTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new(new Dictionary<string, string> { ["App:PublicUrl"] = "https://slotter.example.org/" });

    public async Task InitializeAsync()
    {
        var admin = await _factory.CreateUserAsync("admin", [.. Permissions.All]);
        using var scope = _factory.Services.CreateScope();
        var principal = await scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>().CreateAsync(admin);
        var service = scope.ServiceProvider.GetRequiredService<WikiService>();
        foreach (var (title, audience) in new[] { ("Laser cutter", WikiAudience.Everyone), ("Members", WikiAudience.SignedIn) })
        {
            var result = await service.SaveAsync(principal, new WikiPage { Title = title, Content = "<p><strong>Text</strong></p>", Audience = audience });
            Assert.True(result.Succeeded);
        }
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Page_is_downloaded_as_markdown_when_readable()
    {
        using var visitor = _factory.Client();

        var response = await visitor.GetAsync("/wiki/laser-cutter/export.md");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/markdown", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("laser-cutter.md", response.Content.Headers.ContentDisposition!.FileNameStar ?? response.Content.Headers.ContentDisposition.FileName);
        Assert.StartsWith("# Laser cutter", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync("/wiki/members/export.md")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync("/wiki/unknown/export.md")).StatusCode);
    }

    [Fact]
    public async Task Wiki_zip_contains_the_pages_the_caller_may_read()
    {
        using var visitor = _factory.Client();
        using var member = await _factory.SignedInClientAsync("jdoe");

        static async Task<string[]> EntriesAsync(HttpClient client)
        {
            var response = await client.GetAsync("/wiki/export.zip");
            Assert.Equal("application/zip", response.Content.Headers.ContentType!.MediaType);
            using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
            return zip.Entries.Select(e => e.FullName).Order().ToArray();
        }

        Assert.Equal(["index.md", "laser-cutter.md"], await EntriesAsync(visitor));
        Assert.Equal(["index.md", "laser-cutter.md", "members.md"], await EntriesAsync(member));
    }
}
