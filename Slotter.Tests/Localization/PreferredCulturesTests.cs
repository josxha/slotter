using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Slotter.Authentication;
using Slotter.Data;
using Slotter.Localization;
using Slotter.Tests.Authorization;

namespace Slotter.Tests.Localization;

public sealed class PreferredCulturesTests : IDisposable
{
    private readonly AccessControlFixture _f = new();
    private readonly IServiceScope _scope;
    private readonly PreferredCultures _cultures;

    public PreferredCulturesTests()
    {
        _scope = _f.Services.CreateScope();
        _scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = _scope.ServiceProvider };
        _cultures = _scope.ServiceProvider.GetRequiredService<PreferredCultures>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _f.Dispose();
    }

    private async Task<string?> StoredAsync(string userId)
    {
        await using var db = await _scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync();
        return await db.Users.Where(u => u.Id == userId).Select(u => u.PreferredCulture).SingleAsync();
    }

    [Fact]
    public async Task Set_stores_supported_cultures_and_ignores_others()
    {
        var anna = await _f.CreateUserAsync("anna");
        Assert.Null(await _cultures.GetAsync(anna.Id));

        await _cultures.SetAsync(anna.Id, "de");
        Assert.Equal(("de", "de"), (await _cultures.GetAsync(anna.Id), await StoredAsync(anna.Id)));

        await _cultures.SetAsync(anna.Id, "fr");
        await _cultures.SetAsync(anna.Id, "de-AT");
        Assert.Equal("de", await StoredAsync(anna.Id));
    }

    [Fact]
    public async Task Get_ignores_unsupported_stored_values()
    {
        var anna = await _f.CreateUserAsync("anna");
        await using (var db = await _scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync())
        {
            await db.Users.Where(u => u.Id == anna.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.PreferredCulture, "fr"));
        }

        Assert.Null(await _cultures.GetAsync(anna.Id));
        Assert.Null(await _cultures.GetAsync("unknown"));
    }

    [Fact]
    public async Task Ensure_sets_only_a_missing_culture()
    {
        var anna = await _f.CreateUserAsync("anna");
        var ben = await _f.CreateUserAsync("ben");
        await _cultures.SetAsync(ben.Id, "en");

        await _cultures.EnsureAsync(anna.Id, CultureInfo.GetCultureInfo("de-AT"));
        await _cultures.EnsureAsync(anna.Id, CultureInfo.GetCultureInfo("en"));
        await _cultures.EnsureAsync(ben.Id, CultureInfo.GetCultureInfo("de"));
        await _cultures.EnsureAsync("unknown", CultureInfo.GetCultureInfo("de"));

        Assert.Equal(("de", "en"), (await StoredAsync(anna.Id), await StoredAsync(ben.Id)));
        Assert.Equal("de", await _cultures.GetAsync(anna.Id));
    }

    [Fact]
    public async Task Ensure_ignores_unsupported_cultures()
    {
        var anna = await _f.CreateUserAsync("anna");

        await _cultures.EnsureAsync(anna.Id, CultureInfo.InvariantCulture);
        await _cultures.EnsureAsync(anna.Id, CultureInfo.GetCultureInfo("fr"));

        Assert.Null(await StoredAsync(anna.Id));
    }

    [Fact]
    public async Task Sign_in_sets_a_missing_culture_and_keeps_an_existing_one()
    {
        var users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var signIn = (SlotterSignInManager)_scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
        var anna = new ApplicationUser { UserName = "anna", Email = "anna@example.org", EmailConfirmed = true };
        var ben = new ApplicationUser { UserName = "ben", Email = "ben@example.org", EmailConfirmed = true, PreferredCulture = "en" };
        Assert.True((await users.CreateAsync(anna, "Secret-123")).Succeeded);
        Assert.True((await users.CreateAsync(ben)).Succeeded);

        using (CultureScope.Use(CultureInfo.GetCultureInfo("de")))
        {
            Assert.True((await signIn.PasswordSignInAsync(anna, "Secret-123", false, false)).Succeeded);
            await signIn.SignInAsync(ben, false, SlotterSignInManager.LdapAuthenticationMethod);
        }

        Assert.Equal(("de", "en"), (await StoredAsync(anna.Id), await StoredAsync(ben.Id)));
    }

    [Fact]
    public async Task Middleware_sets_the_request_culture_of_signed_in_users_without_one()
    {
        var anna = await _f.CreateUserAsync("anna");
        var context = new DefaultHttpContext { RequestServices = _scope.ServiceProvider, User = AccessControlFixture.Principal(anna) };
        var called = false;
        var middleware = new PreferredCultureMiddleware(_ => { called = true; return Task.CompletedTask; },
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PreferredCultureMiddleware>.Instance);

        using (CultureScope.Use(CultureInfo.GetCultureInfo("de")))
        {
            await middleware.InvokeAsync(context, _cultures);
            await middleware.InvokeAsync(new DefaultHttpContext { RequestServices = _scope.ServiceProvider }, _cultures);
        }

        Assert.True(called);
        Assert.Equal("de", await StoredAsync(anna.Id));
    }

    [Fact]
    public async Task Provider_returns_the_preferred_culture_of_signed_in_users_only()
    {
        var anna = await _f.CreateUserAsync("anna");
        var ben = await _f.CreateUserAsync("ben");
        await _cultures.SetAsync(anna.Id, "de");
        var provider = new PreferredCultureProvider();

        HttpContext For(ApplicationUser? user) => new DefaultHttpContext
        {
            RequestServices = _scope.ServiceProvider,
            User = user is null ? new System.Security.Claims.ClaimsPrincipal() : AccessControlFixture.Principal(user),
        };

        Assert.Equal("de", (await provider.DetermineProviderCultureResult(For(anna)))!.UICultures.Single().Value);
        Assert.Null(await provider.DetermineProviderCultureResult(For(ben)));
        Assert.Null(await provider.DetermineProviderCultureResult(For(null)));
    }

    [Theory]
    [InlineData("de", null, "en", "de")]
    [InlineData(null, "de", "en", "de")]
    [InlineData(null, null, "de", "de")]
    [InlineData(null, "fr", "", "en")]
    [InlineData("fr", null, "de-AT", "de")]
    public void Email_culture_falls_back_from_preferred_to_stored_to_request_to_english(string? preferred, string? stored, string request,
        string expected)
    {
        using var scope = CultureScope.Use(CultureInfo.GetCultureInfo(request));
        Assert.Equal(expected, EmailCulture.For(new ApplicationUser { PreferredCulture = preferred }, stored).Name);
    }

    [Fact]
    public void Culture_scope_restores_both_cultures()
    {
        using var outer = CultureScope.Use(CultureInfo.GetCultureInfo("en"));
        using (CultureScope.Use(CultureInfo.GetCultureInfo("de")))
        {
            Assert.Equal(("de", "de"), (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name));
        }

        Assert.Equal(("en", "en"), (CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name));
    }
}
