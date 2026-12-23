using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Slotter.Components.Layout;
using Slotter.Configuration;

namespace Slotter.Tests.Components;

/// <summary>The interactive user menu for anonymous visitors (app-layout, "User menu", "Legal documents in the user menu").</summary>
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

    [Fact]
    public async Task Configured_legal_documents_follow_the_account_entries()
    {
        var terms = Path.Combine(Directory.CreateTempSubdirectory("slotter-menu-").FullName, "terms.md");
        File.WriteAllText(terms, "# Terms");
        var options = Options.Create(new Slotter.Legal.LegalOptions
        {
            LegalNotice = { Url = "https://example.org/imprint" },
            TermsOfUse = { File = terms },
        });
        Context.Services.AddSingleton(new Slotter.Legal.LegalDocuments(options, App.Services.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>()));
        Context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var cut = RenderPage<UserMenu>();

        await cut.InvokeAsync(() => cut.Find("button").Click());

        var links = Popovers!.FindAll("a");
        Assert.Equal(["account/login", "account/register", "https://example.org/imprint", "terms-of-use"], links.Select(a => a.GetAttribute("href")));
        Assert.Equal("_blank", links[2].GetAttribute("target"));
        Assert.Null(links[3].GetAttribute("target"));
        Assert.Contains("Legal notice", links[2].TextContent);
    }

    [Fact]
    public async Task No_legal_entries_without_documents()
    {
        Context.Renderer.SetRendererInfo(new RendererInfo("Server", isInteractive: true));
        var cut = RenderPage<UserMenu>();

        await cut.InvokeAsync(() => cut.Find("button").Click());

        Assert.DoesNotContain(Popovers!.FindAll("a"), a => a.TextContent.Contains("Legal notice") || a.GetAttribute("href") == "terms-of-use");
    }
}
