using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Authentication;
using Slotter.Configuration;

namespace Slotter.Tests.Authentication;

public class OidcRegistrationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection().AddLogging().AddAppSettings(configuration);
        services.AddAuthentication().AddIdentityCookies();
        services.AddOidcSignIn(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task Disabled_oidc_registers_no_scheme()
    {
        using var sp = Build([]);

        Assert.Null(await sp.GetRequiredService<IAuthenticationSchemeProvider>().GetSchemeAsync(OidcOptions.Scheme));
    }

    [Fact]
    public async Task Enabled_oidc_configures_the_handler_from_the_settings()
    {
        using var sp = Build(new()
        {
            ["Oidc:Enabled"] = "true",
            ["Oidc:DisplayName"] = "Example ID",
            ["Oidc:Authority"] = "https://idp.example.org",
            ["Oidc:ClientId"] = "slotter",
            ["Oidc:ClientSecret"] = "secret",
            ["Oidc:Scopes:0"] = "openid",
            ["Oidc:Scopes:1"] = "email",
        });

        var scheme = await sp.GetRequiredService<IAuthenticationSchemeProvider>().GetSchemeAsync(OidcOptions.Scheme);
        var o = sp.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OidcOptions.Scheme);

        Assert.Equal("Example ID", scheme!.DisplayName);
        Assert.Equal(("https://idp.example.org", "slotter", "secret", "code"), (o.Authority, o.ClientId, o.ClientSecret, o.ResponseType));
        Assert.Equal((true, false, false, "/signin-oidc"), (o.UsePkce, o.MapInboundClaims, o.SaveTokens, o.CallbackPath.Value));
        Assert.Equal(IdentityConstants.ExternalScheme, o.SignInScheme);
        Assert.Equal(["openid", "email"], o.Scope);
    }
}
