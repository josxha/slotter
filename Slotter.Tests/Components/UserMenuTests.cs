using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Components.Layout;
using Slotter.Configuration;

namespace Slotter.Tests.Components;

/// <summary>The interactive user menu for anonymous visitors (app-layout, "User menu").</summary>
public sealed class UserMenuTests : PageTestContext
{
    [Theory]
    [InlineData(true, new[] { "account/login", "account/register" })]
    [InlineData(false, new[] { "account/login" })]
    public async Task Anonymous_visitor_gets_register_only_while_registration_is_allowed(bool allowed, string[] expected)
    {
        Context.Services.AddSingleton(new Slotter.Authentication.SignInModes(Options.Create(new AccountOptions { AllowRegistration = allowed }),
            Options.Create(new Slotter.Authentication.OidcOptions()), App.Services.GetRequiredService<Slotter.Authentication.LdapAuthenticator>()));
        Context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var cut = RenderPage<UserMenu>();

        await cut.InvokeAsync(() => cut.Find("button").Click());

        Assert.Equal(expected, Popovers!.FindAll("a").Select(a => a.GetAttribute("href")));
    }
}
