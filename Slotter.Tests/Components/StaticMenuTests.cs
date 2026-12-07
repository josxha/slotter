using System.Text.RegularExpressions;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>Static SSR account pages show the language and user menus as dropdowns (HTML popovers), like interactive pages.</summary>
public sealed class StaticMenuTests : IAsyncLifetime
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
    [InlineData("/account/login")]
    [InlineData("/account/register")]
    public async Task Account_pages_show_language_and_user_menu_as_dropdowns(string path)
    {
        var html = await _client.GetStringAsync(path);

        var language = Popover(html, "language-menu");
        Assert.Contains("culture/set?culture=de", language);
        Assert.Contains("German", language);
        Assert.Contains("English", language); // current language, disabled

        var user = Popover(html, "user-menu");
        Assert.Contains("href=\"account/login\"", user);
        Assert.Contains("href=\"account/register\"", user);

        // No entries in the app bar outside the menus.
        var appBar = Regex.Match(html, "<header [\\s\\S]*?</header>").Value;
        Assert.Contains("popovertarget=\"language-menu\"", appBar);
        var outside = appBar.Replace(language, "").Replace(user, "");
        Assert.DoesNotContain("href=\"account/", outside);
        Assert.DoesNotContain("culture/set?culture=", outside);
    }

    /// <summary>The popover element <paramref name="id"/>, after checking that a button opens it.</summary>
    private static string Popover(string html, string id)
    {
        Assert.Matches($"<button [^>]*popovertarget=\"{id}\"", html);
        var match = Regex.Match(html, $"<div [^>]*id=\"{id}\"[^>]*popover[\\s\\S]*?</div>");
        Assert.True(match.Success, $"No popover #{id}");
        return match.Value;
    }
}
