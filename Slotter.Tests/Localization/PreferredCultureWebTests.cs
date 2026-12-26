using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Data;
using Slotter.Tests.Web;

namespace Slotter.Tests.Localization;

/// <summary>Preferred culture through the HTTP pipeline: language selection, request culture, sign-in and registration.</summary>
public sealed class PreferredCultureWebTests : IAsyncLifetime
{
    private readonly SlotterWebFactory _factory = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private HttpClient Client(string acceptLanguage = "en")
    {
        var client = _factory.Client();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(acceptLanguage);
        return client;
    }

    private async Task<string?> StoredAsync(string userName)
    {
        using var scope = _factory.Services.CreateScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Users.Where(u => u.UserName == userName).Select(u => u.PreferredCulture).SingleAsync();
    }

    private async Task SetStoredAsync(string userName, string? culture)
    {
        using var scope = _factory.Services.CreateScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        await db.Users.Where(u => u.UserName == userName).ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredCulture, culture));
    }

    private static async Task<string> LangAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/account/manage");
        var start = html.IndexOf("<html lang=\"", StringComparison.Ordinal) + "<html lang=\"".Length;
        return html[start..html.IndexOf('"', start)];
    }

    [Fact]
    public async Task Choosing_a_language_while_signed_in_applies_in_other_browsers()
    {
        var first = await _factory.SignedInClientAsync("jdoe");
        Assert.Equal("en", await StoredAsync("jdoe"));

        var response = await first.GetAsync("/culture/set?culture=de&redirectUri=%2Faccount%2Fmanage");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(".AspNetCore.Culture=", StringComparison.Ordinal));

        var second = Client();
        await SlotterWebFactory.SignInAsync(second, "jdoe");
        Assert.Equal(("de", "de", "de"), (await StoredAsync("jdoe"), await LangAsync(first), await LangAsync(second)));
    }

    [Fact]
    public async Task Choosing_a_language_while_signed_out_changes_no_account_but_sets_a_missing_one_at_sign_in()
    {
        await _factory.CreateUserAsync("anna");
        await _factory.CreateUserAsync("ben");
        await SetStoredAsync("anna", null);
        await SetStoredAsync("ben", "en");
        var client = Client();

        await client.GetAsync("/culture/set?culture=de&redirectUri=%2F");
        Assert.Equal(((string?)null, (string?)"en"), (await StoredAsync("anna"), await StoredAsync("ben")));

        await SlotterWebFactory.SignInAsync(client, "anna");
        Assert.Equal(("de", "de"), (await StoredAsync("anna"), await LangAsync(client)));

        var other = Client();
        await other.GetAsync("/culture/set?culture=de&redirectUri=%2F");
        await SlotterWebFactory.SignInAsync(other, "ben");
        Assert.Equal(("en", "en"), (await StoredAsync("ben"), await LangAsync(other)));
    }

    [Fact]
    public async Task Session_of_an_account_without_a_preferred_language_sets_the_browser_language()
    {
        await _factory.CreateUserAsync("jdoe");
        var client = Client("de-DE");
        await SlotterWebFactory.SignInAsync(client, "jdoe");
        // As for accounts from before preferred languages, still signed in through "remember me".
        await SetStoredAsync("jdoe", null);
        _factory.Services.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>().Remove(Slotter.Localization.PreferredCultures.CacheKey(await IdAsync("jdoe")));

        Assert.Equal("de", await LangAsync(client));
        Assert.Equal("de", await StoredAsync("jdoe"));
    }

    private async Task<string> IdAsync(string userName)
    {
        using var scope = _factory.Services.CreateScope();
        await using var db = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Users.Where(u => u.UserName == userName).Select(u => u.Id).SingleAsync();
    }

    [Fact]
    public async Task Registration_stores_the_current_language()
    {
        var response = await Client("de").PostFormAsync("/account/register", "register", new()
        {
            ["Input.Email"] = "anna@example.org",
            ["Input.Password"] = SlotterWebFactory.UserPassword,
            ["Input.ConfirmPassword"] = SlotterWebFactory.UserPassword,
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("de", await StoredAsync("anna@example.org"));
    }
}
