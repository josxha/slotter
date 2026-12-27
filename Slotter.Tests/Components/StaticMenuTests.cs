using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Components;

/// <summary>Static SSR account pages show the language and user menus as dropdowns (HTML popovers), like interactive pages.</summary>
public sealed class StaticMenuTests : IAsyncLifetime
{
    private const string Password = "Secret-123";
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
        var appBar = await AppBar(path);

        var language = Popover(appBar, "language-menu");
        var german = Assert.Single(language.QuerySelectorAll("a"), a => a.GetAttribute("href")!.Contains("culture=de"));
        Assert.Equal("false", german.GetAttribute("data-enhance-nav"));
        Assert.Contains("Deutsch", german.TextContent);
        // Each language is named in its own language and marked as such.
        Assert.Equal("de", german.GetAttribute("lang"));
        Assert.Equal("de", german.GetAttribute("hreflang"));
        // The current language is listed, but disabled and without link.
        var english = Assert.Single(language.Children, e => e.TextContent.Contains("English"));
        Assert.True(english.HasAttribute("disabled"));
        Assert.Null(english.GetAttribute("href"));

        var user = Popover(appBar, "user-menu");
        Assert.Equal(["account/login", "account/register"], user.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));

        AssertNoEntriesOutsideMenus(appBar);
    }

    [Fact]
    public async Task Signed_in_user_gets_profile_and_sign_out_in_the_menu()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var account = new ApplicationUser { UserName = "jdoe", Email = "jdoe@example.org", EmailConfirmed = true, FirstName = "Jane", LastName = "Doe" };
            Assert.True((await users.CreateAsync(account, Password)).Succeeded);
        }

        await _client.PostFormAsync("/account/login", "login", new() { ["Input.UserName"] = "jdoe", ["Input.Password"] = Password });
        var appBar = await AppBar("/account/manage");

        Assert.Contains("Jane Doe", Button(appBar, "user-menu").TextContent);
        var menu = Popover(appBar, "user-menu");
        // The first account is an administrator and may start a view.
        Assert.Equal(["account/manage", "view-as"], menu.QuerySelectorAll("a").Select(a => a.GetAttribute("href")));
        var form = Assert.Single(menu.QuerySelectorAll("form"));
        Assert.Equal("account/logout", form.GetAttribute("action"));
        Assert.NotNull(form.QuerySelector("button[type=submit]"));
        AssertNoEntriesOutsideMenus(appBar);
    }

    private async Task<IElement> AppBar(string path)
    {
        var document = new HtmlParser().ParseDocument(await _client.GetStringAsync(path));
        return document.QuerySelector("header.mud-appbar") ?? throw new Xunit.Sdk.XunitException("No app bar");
    }

    private static IElement Button(IElement appBar, string id) =>
        appBar.QuerySelector($"button[popovertarget='{id}']") ?? throw new Xunit.Sdk.XunitException($"No button for #{id}");

    /// <summary>The popover <paramref name="id"/>, after checking that a button opens it.</summary>
    private static IElement Popover(IElement appBar, string id)
    {
        Button(appBar, id);
        var popover = appBar.QuerySelector($"#{id}") ?? throw new Xunit.Sdk.XunitException($"No popover #{id}");
        Assert.True(popover.HasAttribute("popover"));
        return popover;
    }

    /// <summary>Account and language links appear only inside the popovers.</summary>
    private static void AssertNoEntriesOutsideMenus(IElement appBar)
    {
        var outside = appBar.QuerySelectorAll("a[href^='account/'], a[href*='culture/set'], form")
            .Where(e => e.Closest("[popover]") is null);
        Assert.Empty(outside);
    }
}
