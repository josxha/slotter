using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Tests.Web;

namespace Slotter.Tests.Branding;

/// <summary>Configured logo, tab icon and primary colour through HTTP: served files, header, tab icon link, theme (app-layout).</summary>
public sealed class BrandingEndpointTests : IAsyncLifetime
{
    private const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"10\" height=\"10\"/>";
    private static readonly string Root = Directory.CreateTempSubdirectory("slotter-branding-").FullName;
    private readonly SlotterWebFactory _factory = new(Settings());
    private HttpClient _client = default!;

    private static Dictionary<string, string> Settings()
    {
        File.WriteAllText(Path.Combine(Root, "logo.svg"), Svg);
        File.WriteAllBytes(Path.Combine(Root, "icon.png"), [0x89, 0x50, 0x4E, 0x47]);
        return new()
        {
            ["App:Name"] = "Lab booking",
            ["App:Logo"] = Path.Combine(Root, "logo.svg"),
            ["App:Favicon"] = Path.Combine(Root, "icon.png"),
            ["App:PrimaryColor"] = "#7B1FA2",
        };
    }

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Logo_is_served_without_signing_in_with_cache_and_sandbox_headers()
    {
        var path = _factory.Services.GetRequiredService<Slotter.Branding.BrandingAssets>().LogoPath;
        var response = await _client.GetAsync("/" + path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Svg, await response.Content.ReadAsStringAsync());
        Assert.Contains("immutable", response.Headers.CacheControl!.ToString());
        Assert.StartsWith("sandbox", string.Join(";", response.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal("nosniff", string.Join("", response.Headers.GetValues("X-Content-Type-Options")));
    }

    [Fact]
    public async Task Other_versions_are_revalidated()
    {
        var response = await _client.GetAsync("/branding/logo?v=old");

        Assert.True(response.Headers.CacheControl!.NoCache);
    }

    [Fact]
    public async Task Favicon_is_served_without_sandbox_header()
    {
        var response = await _client.GetAsync("/branding/favicon");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType!.MediaType);
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task Sign_in_page_links_the_configured_tab_icon_and_logo()
    {
        var html = await _client.GetStringAsync("/account/login");

        Assert.Matches("<link rel=\"icon\" type=\"image/png\" href=\"branding/favicon\\?v=[0-9a-f]{8}\"", html);
        Assert.Matches("src=\"branding/logo\\?v=[0-9a-f]{8}\"", html);
        Assert.Contains("alt=\"Lab booking logo\"", html);
        Assert.DoesNotContain("images/logo.png", html);
    }

    [Fact]
    public async Task Home_page_uses_name_and_primary_colour()
    {
        var html = await _client.GetStringAsync("/");

        Assert.Contains("Welcome to Lab booking", html);
        Assert.Contains("--mud-palette-primary: rgba(123,31,162,1)", html);
        Assert.DoesNotMatch("Slotter(?![.a-z0-9]*\\.styles\\.css)", html);
    }
}

/// <summary>Without branding settings the Slotter logo and icon are used and nothing is served under /branding.</summary>
public sealed class BrandingDefaultsTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();
    private HttpClient _client = default!;

    public Task InitializeAsync()
    {
        _client = _factory.Client();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Theory]
    [InlineData("/branding/logo")]
    [InlineData("/branding/favicon")]
    public async Task Nothing_is_served(string path) => Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(path)).StatusCode);

    [Fact]
    public async Task Pages_use_the_Slotter_logo_and_icon()
    {
        var html = await _client.GetStringAsync("/account/login");

        Assert.Contains("href=\"favicon.png\"", html);
        Assert.Contains("src=\"images/logo.png\"", html);
    }
}
